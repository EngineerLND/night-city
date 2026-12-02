// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Numerics;
using Content.Server._NC.Vehicle.AV.Components;
using Content.Server.Explosion.EntitySystems;
using Content.Shared._NC.ActionResolution;
using Content.Shared._NC.Combat.Physical;
using Content.Shared._NC.Vehicle.AV.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Mobs.Components;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._NC.Vehicle.AV.Systems;

/// <summary>
/// Losing lift brings an AV down for real: it falls faster and faster, spins and stops answering the stick, and the
/// impact hurts everyone aboard and under it, smashes whatever it comes down on and, hard enough, blows the wreck up.
/// Hits on the cabin's outer walls, windows and doors carry through to the lift fans and the fuel tank.
/// </summary>
public sealed partial class NCAVSystem
{
    private static readonly ProtoId<NCBodyImpactPatternPrototype> CrashOccupantPattern = "NCCrashLanding";

    [Dependency] private ExplosionSystem _explosions = default!;

    /// <summary>Which way each falling AV spins: +1 or -1.</summary>
    private readonly Dictionary<EntityUid, float> _fallSpin = [];

    private readonly List<EntityUid> _crashScratch = [];

    private void InitializeCrash()
    {
        SubscribeLocalEvent<NCAVPlatingComponent, DamageChangedEvent>(OnPlatingDamaged);
    }

    /// <summary>Marks the outer walls, windows and doors of an AV cabin, so hits on them reach the fans and the tank.</summary>
    public void MarkPlating(EntityUid av)
    {
        var children = Transform(av).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (Transform(child).Anchored && IsTall(child))
                EnsureComp<NCAVPlatingComponent>(child);
        }
    }

    /// <summary>Share of the lift the AV is missing to hold itself up, 0 when it flies normally.</summary>
    private static float LiftDeficit(NCAVComponent av, PhysicsComponent body, float availableLift)
    {
        var hoverLift = Math.Max(body.Mass * av.Gravity, 0.001f);
        return Math.Clamp(1f - availableLift / hoverLift, 0f, 1f);
    }

    private void SetFalling(Entity<NCAVComponent> ent, bool falling)
    {
        if (!falling)
        {
            _fallSpin.Remove(ent);
            ent.Comp.FallDistance = 0f;
            ent.Comp.FallThroughLevels = false;
        }
        else if (!_fallSpin.ContainsKey(ent))
        {
            _fallSpin[ent] = _random.Prob(0.5f) ? 1f : -1f;
            Lurch(ent);
        }

        if (ent.Comp.Falling == falling)
            return;

        ent.Comp.Falling = falling;
        Dirty(ent, ent.Comp);
    }

    /// <summary>Descent speed of an AV falling through levels: one level per <see cref="NCAVComponent.FallLevelTime"/>.</summary>
    private static float LevelFallSpeed(NCAVComponent av)
    {
        return 1f / Math.Max(av.FallLevelTime - LevelTransitionTime, 0.1f);
    }

    /// <summary>
    /// How hard a falling AV comes down: its real speed, or, if it fell slowly through levels, the speed a free fall
    /// from the same height would have reached, so a slow fall from high up still wrecks it.
    /// </summary>
    private static float ImpactSpeed(NCAVComponent av)
    {
        var speed = -av.VerticalVelocity;
        if (!av.Falling || av.FallDistance <= 0f)
            return speed;

        var fromHeight = MathF.Sqrt(2f * Math.Max(av.FallAcceleration, 0f) * av.FallDistance);
        return Math.Max(speed, Math.Min(fromHeight, Math.Max(av.MaxFallSpeed, av.MaxVerticalSpeed)));
    }

    /// <summary>
    /// The moment the lift goes the hull lurches on: along its way if it was moving, any way at all from a hover, and
    /// from then on the wreck is carried by that way while it falls.
    /// </summary>
    private void Lurch(Entity<NCAVComponent> ent)
    {
        if (!_physicsQuery.TryComp(ent, out var body))
            return;

        var velocity = body.LinearVelocity;
        var speed = velocity.Length();
        var lurch = Math.Max(ent.Comp.FallLurchSpeed, 0f);
        if (speed >= lurch)
            return;

        var direction = speed > 0.1f ? velocity / speed : _random.NextAngle().ToVec();
        _physics.SetLinearVelocity(ent, direction * lurch, body: body);
    }

    /// <summary>Yaw a falling AV is pushed towards; the less lift it has, the faster it spins.</summary>
    private float FallSpin(Entity<NCAVComponent> ent, float deficit)
    {
        return _fallSpin.GetValueOrDefault(ent, 1f) * ent.Comp.FallSpinRate * deficit;
    }

    private void OnPlatingDamaged(Entity<NCAVPlatingComponent> ent, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased || args.DamageDelta is not { } delta ||
            Transform(ent).GridUid is not { } grid || !TryComp<NCAVComponent>(grid, out var av))
        {
            return;
        }

        var through = DamageSpecifier.GetPositive(delta) * av.PlatingTransfer;
        if (through.Empty)
            return;

        EntityUid? tank = null;
        _crashScratch.Clear();
        var children = Transform(grid).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (HasComp<NCAVLifterComponent>(child))
                _crashScratch.Add(child);
            else if (HasComp<NCAVFuelTankComponent>(child))
                tank = child;
        }

        EntityUid? target = null;
        if (tank != null && (_crashScratch.Count == 0 || _random.Prob(av.PlatingTankChance)))
            target = tank;
        else if (_crashScratch.Count > 0)
            target = _random.Pick(_crashScratch);
        if (target is { } hit)
            _damageable.TryChangeDamage(hit, through, origin: args.Origin);
    }

    /// <summary>
    /// The wreck of a falling AV that cannot set down cleanly still comes down where it is, unless another AV is
    /// in the way; walls, windows and doors under it are smashed.
    /// </summary>
    private bool CanCrashDown(Entity<MapGridComponent> avGrid)
    {
        var mapId = Transform(avGrid).MapID;
        foreach (var tile in _maps.GetAllTiles(avGrid, avGrid.Comp))
        {
            var world = _transform.ToMapCoordinates(_maps.GridTileToLocal(avGrid, avGrid.Comp, tile.GridIndices)).Position;
            _gridScratch.Clear();
            var probe = new Box2(world - new Vector2(TileProbeHalfSize), world + new Vector2(TileProbeHalfSize));
            _maps.FindGridsIntersecting(mapId, probe, ref _gridScratch, includeMap: true);
            foreach (var candidate in _gridScratch)
            {
                if (candidate.Owner != avGrid.Owner && HasComp<NCAVComponent>(candidate))
                    return false;
            }
        }

        return HasAnySupport(avGrid);
    }

    /// <summary>A falling AV hit another AV under it: both take the blow and the falling one stops for a moment.</summary>
    private void CrashOntoAV(Entity<NCAVComponent> ent, float impactSpeed)
    {
        if (impactSpeed < ent.Comp.CrashImpactSpeed)
            return;

        HardLanding(ent, impactSpeed);
        HurtOccupants(ent, impactSpeed);
        _audio.PlayPvs(ent.Comp.CrashSound, ent);
    }

    /// <summary>The blow of a crash: people aboard are thrown about, the flight computer is hurt, a hard one explodes.</summary>
    private void CrashImpact(Entity<NCAVComponent> ent, float impactSpeed)
    {
        HurtOccupants(ent, impactSpeed);
        if (Avionics(ent) is { } avionics)
            Damage(avionics, (impactSpeed - ent.Comp.HardLandingSpeed) * ent.Comp.CrashImpactAvionicsDamage);
        _audio.PlayPvs(ent.Comp.CrashSound, ent);

        if (impactSpeed < ent.Comp.ExplodeImpactSpeed || !_gridQuery.TryComp(ent, out var grid))
            return;

        var centre = _transform.ToMapCoordinates(new Robust.Shared.Map.EntityCoordinates(ent, grid.LocalAABB.Center));
        var intensity = ent.Comp.CrashExplosionIntensity * (0.5f + 0.5f * Math.Clamp(ent.Comp.Fuel, 0f, 1f));
        _explosions.QueueExplosion(centre, ent.Comp.CrashExplosionType, intensity, ent.Comp.CrashExplosionSlope,
            ent.Comp.CrashExplosionMaxTile, ent, canCreateVacuum: false);
    }

    private EntityUid? Avionics(EntityUid av)
    {
        var children = Transform(av).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (HasComp<NCAVAvionicsComponent>(child))
                return child;
        }

        return null;
    }

    private void HurtOccupants(Entity<NCAVComponent> ent, float impactSpeed)
    {
        var trauma = (impactSpeed - ent.Comp.HardLandingSpeed) * ent.Comp.CrashOccupantTrauma;
        if (trauma <= 0f)
            return;

        _crashScratch.Clear();
        var query = EntityQueryEnumerator<MobStateComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.GridUid == ent.Owner)
                _crashScratch.Add(uid);
        }

        foreach (var mob in _crashScratch)
        {
            if (!_bodyImpact.TryApply(mob, CrashOccupantPattern, trauma, new Vector2(0f, -1f), ent, NCActionResolutionId.New()))
            {
                _damageable.TryChangeDamage(mob,
                    new DamageSpecifier(_prototypes.Index(CrushFallback), Content.Shared.FixedPoint.FixedPoint2.New(trauma)),
                    origin: ent);
            }
        }
    }
}
