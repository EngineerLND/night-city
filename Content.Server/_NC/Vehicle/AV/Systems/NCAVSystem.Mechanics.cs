// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using Content.Server._NC.Vehicle.AV.Components;
using Content.Shared._NC.Vehicle.AV.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._NC.Vehicle.AV.Systems;

/// <summary>
/// AV upkeep: lift fans wear in flight and lose lift as they take damage, the fans burn fuel from the tanks aboard,
/// and a damaged flight computer weakens control. Crashes into obstacles and hard landings damage the fans and the
/// avionics. Fans and the computer are mended with a welder; tanks are refilled by pouring fuel in.
/// </summary>
public sealed partial class NCAVSystem
{
    private static readonly TimeSpan MechanicsInterval = TimeSpan.FromSeconds(1);
    private static readonly ProtoId<DamageTypePrototype> Structural = "Structural";

    /// <summary>Below this avionics condition the flight computer no longer stabilises the AV.</summary>
    private const float StabilisationThreshold = 0.5f;

    [Dependency] private SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private IRobustRandom _random = default!;

    /// <summary>AVs whose tanks ran dry: their fans give no lift.</summary>
    private readonly HashSet<EntityUid> _dry = [];
    private readonly Dictionary<EntityUid, float> _avionics = [];
    private TimeSpan _nextMechanics;

    /// <summary>Share of its lift a fan still gives, from its damage.</summary>
    public float FanCondition(EntityUid fan, NCAVLifterComponent lifter)
    {
        if (!TryComp<DamageableComponent>(fan, out var damage) || lifter.BreakDamage <= 0f)
            return 1f;

        return Math.Clamp(1f - _damageable.GetTotalDamage((fan, damage)).Float() / lifter.BreakDamage, 0f, 1f);
    }

    private float AvionicsFactor(EntityUid av)
    {
        return _avionics.GetValueOrDefault(av, 1f);
    }

    private void UpdateMechanics()
    {
        if (_motionTiming.CurTime < _nextMechanics)
            return;

        var seconds = (float) MechanicsInterval.TotalSeconds;
        _nextMechanics = _motionTiming.CurTime + MechanicsInterval;
        foreach (var uid in _avs)
        {
            if (!TryComp<NCAVComponent>(uid, out var av))
                continue;

            float fuel = 0f, capacity = 0f, condition = 0f, avionics = 1f;
            int fans = 0, working = 0;
            var tanks = new List<Entity<NCAVFuelTankComponent>>();
            var children = Transform(uid).ChildEnumerator;
            while (children.MoveNext(out var child))
            {
                if (TryComp<NCAVFuelTankComponent>(child, out var tank) &&
                    _solutions.TryGetSolution(child, tank.Solution, out _, out var solution))
                {
                    tanks.Add((child, tank));
                    fuel += solution.GetTotalPrototypeQuantity(tank.Reagent).Float();
                    capacity += solution.MaxVolume.Float();
                }
                else if (TryComp<NCAVLifterComponent>(child, out var lifter))
                {
                    fans++;
                    var fanCondition = FanCondition(child, lifter);
                    condition += fanCondition;
                    if (fanCondition > 0f)
                        working++;
                    // Bearings and blades wear while they carry the AV.
                    if (av.Airborne && fanCondition > 0f && av.FanWearPerSecond > 0f)
                        Damage(child, av.FanWearPerSecond * seconds);
                }
                else if (TryComp<NCAVAvionicsComponent>(child, out var computer) &&
                         TryComp<DamageableComponent>(child, out var damage) && computer.BreakDamage > 0f)
                {
                    avionics = Math.Clamp(1f - _damageable.GetTotalDamage((child, damage)).Float() / computer.BreakDamage, 0f, 1f);
                }
            }

            // Flying burns fuel, more when the pilot works the AV hard.
            if (av.Airborne && tanks.Count > 0 && fuel > 0f)
            {
                var speed = _physicsQuery.TryComp(uid, out var body) ? body.LinearVelocity.Length() : 0f;
                var load = 0.5f + 0.5f * Math.Clamp(speed / Math.Max(av.MaxPlanarSpeed, 0.01f) +
                    Math.Abs(av.VerticalVelocity) / Math.Max(av.MaxVerticalSpeed, 0.01f), 0f, 1f);
                var burn = av.FuelPerSecond * seconds * load;
                foreach (var tank in tanks)
                {
                    if (burn <= 0f || !_solutions.TryGetSolution(tank.Owner, tank.Comp.Solution, out var soln, out _))
                        continue;

                    burn -= _solutions.RemoveReagent(soln.Value, tank.Comp.Reagent, FixedPoint2.New(burn)).Float();
                }

                fuel = Math.Max(0f, fuel - av.FuelPerSecond * seconds * load);
            }

            if (tanks.Count > 0 && fuel <= 0.001f)
                _dry.Add(uid);
            else
                _dry.Remove(uid);
            _avionics[uid] = avionics;

            var fuelShare = tanks.Count == 0 ? 1f : capacity > 0f ? fuel / capacity : 0f;
            var fanShare = fans == 0 ? 0f : condition / fans;
            if (MathF.Abs(av.Fuel - fuelShare) > 0.002f || MathF.Abs(av.FanCondition - fanShare) > 0.002f ||
                MathF.Abs(av.Avionics - avionics) > 0.002f || av.FansWorking != working || av.FansTotal != fans)
            {
                av.Fuel = fuelShare;
                av.FanCondition = fanShare;
                av.Avionics = avionics;
                av.FansWorking = working;
                av.FansTotal = fans;
                Dirty(uid, av);
            }
        }
    }

    /// <summary>The AV hit something hard enough to hurt: a random fan and the flight computer take it.</summary>
    private void Crash(Entity<NCAVComponent> ent, float lostSpeed)
    {
        var excess = lostSpeed - ent.Comp.CrashSpeed;
        if (excess <= 0f)
            return;

        var fans = new List<EntityUid>();
        EntityUid? computer = null;
        var children = Transform(ent).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (HasComp<NCAVLifterComponent>(child))
                fans.Add(child);
            else if (HasComp<NCAVAvionicsComponent>(child))
                computer = child;
        }

        if (fans.Count > 0)
            Damage(_random.Pick(fans), excess * ent.Comp.CrashFanDamage);
        if (computer is { } avionics)
            Damage(avionics, excess * ent.Comp.CrashAvionicsDamage);
    }

    /// <summary>Coming down too fast hurts every fan.</summary>
    private void HardLanding(Entity<NCAVComponent> ent, float descentSpeed)
    {
        var excess = descentSpeed - ent.Comp.HardLandingSpeed;
        if (excess <= 0f)
            return;

        // Collected first: a fan broken by the blow drops its scrap onto the grid.
        var fans = new List<EntityUid>();
        var children = Transform(ent).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (HasComp<NCAVLifterComponent>(child))
                fans.Add(child);
        }

        foreach (var fan in fans)
            Damage(fan, excess * ent.Comp.HardLandingDamage);
    }

    private void Damage(EntityUid uid, float amount)
    {
        if (amount <= 0f || !float.IsFinite(amount))
            return;

        _damageable.TryChangeDamage(uid, new DamageSpecifier(_prototypes.Index(Structural), FixedPoint2.New(amount)),
            ignoreResistances: true);
    }
}
