// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Numerics;
using Content.Server._NC.Combat.Physical;
using Content.Shared._NC.ActionResolution;
using Content.Shared._NC.Combat.Physical;
using Content.Shared._NC.Vehicle.AV.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Destructible;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs.Components;
using Content.Shared.Tag;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._NC.Vehicle.AV.Systems;

/// <summary>Setting down crushes what is under the AV: low structures break, people are hurt and shoved aside.</summary>
public sealed partial class NCAVSystem
{
    private static readonly ProtoId<TagPrototype> WallTag = "Wall";
    private static readonly ProtoId<TagPrototype> WindowTag = "Window";
    private static readonly ProtoId<NCBodyImpactPatternPrototype> CrushPattern = "NCFallenOn";
    private static readonly ProtoId<DamageTypePrototype> CrushFallback = "Blunt";

    /// <summary>How far outside the hull someone under it is shoved, in tiles.</summary>
    private const float CrushShove = 0.7f;

    [Dependency] private TagSystem _tags = default!;
    [Dependency] private SharedDestructibleSystem _destructible = default!;
    [Dependency] private NCBodyImpactSystem _bodyImpact = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;

    private readonly HashSet<Entity<MobStateComponent>> _crushMobs = [];

    /// <param name="traumaScale">How much harder than a normal landing people under the hull are hit.</param>
    /// <param name="wreck">A crashing wreck also smashes the walls, windows and doors it comes down on.</param>
    private void CrushUnder(Entity<NCAVComponent> ent, float traumaScale = 1f, bool wreck = false)
    {
        if (!_gridQuery.TryComp(ent, out var grid))
            return;

        var xform = Transform(ent);
        var mapId = xform.MapID;
        var worldMatrix = _transform.GetWorldMatrix(xform);

        // Lamps, benches, railings and the like on the floor under the footprint break; a wreck takes the walls too.
        foreach (var tile in _maps.GetAllTiles(ent, grid))
        {
            var world = _transform.ToMapCoordinates(_maps.GridTileToLocal(ent, grid, tile.GridIndices)).Position;
            _gridScratch.Clear();
            var probe = new Box2(world - new Vector2(TileProbeHalfSize), world + new Vector2(TileProbeHalfSize));
            _maps.FindGridsIntersecting(mapId, probe, ref _gridScratch, includeMap: true);
            foreach (var support in _gridScratch)
            {
                if (support.Owner == ent.Owner || !_maps.TryGetTileRef(support, support.Comp, world, out var floor))
                    continue;

                var anchored = _maps.GetAnchoredEntitiesEnumerator(support, support.Comp, floor.GridIndices);
                var crushed = new List<EntityUid>();
                while (anchored.MoveNext(out var uid))
                {
                    if (_physicsQuery.TryComp(uid.Value, out var physics) && physics.CanCollide && physics.Hard &&
                        (wreck || !IsTall(uid.Value)))
                    {
                        crushed.Add(uid.Value);
                    }
                }

                foreach (var uid in crushed)
                    _destructible.DestroyEntity(uid);
            }
        }

        // People under the hull are hurt and shoved out to the nearer side.
        if (!Matrix3x2.Invert(worldMatrix, out var inverse))
            return;

        var local = grid.LocalAABB;
        _crushMobs.Clear();
        _lookup.GetEntitiesIntersecting(mapId, worldMatrix.TransformBox(local), _crushMobs);
        foreach (var mob in _crushMobs)
        {
            var mobXform = Transform(mob);
            if (mobXform.GridUid == ent.Owner)
                continue;

            var position = Vector2.Transform(_transform.GetWorldPosition(mobXform), inverse);
            if (!local.Contains(position))
                continue;

            var side = position.X < local.Center.X ? -1f : 1f;
            var shoved = new Vector2(side < 0 ? local.Left - CrushShove : local.Right + CrushShove, position.Y);
            var direction = Vector2.TransformNormal(new Vector2(side, 0f), worldMatrix);
            var trauma = ent.Comp.CrushTrauma * traumaScale;
            if (!_bodyImpact.TryApply(mob, CrushPattern, trauma, direction, ent, NCActionResolutionId.New()))
            {
                _damageable.TryChangeDamage(mob.Owner,
                    new DamageSpecifier(_prototypes.Index(CrushFallback), FixedPoint2.New(trauma)), origin: ent);
            }

            _transform.SetWorldPosition(mob, Vector2.Transform(shoved, worldMatrix));
        }
    }
}
