// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Content.Server._NC.Vehicle.AV.Components;
using Content.Server.Emp;
using Content.Server.Power.Components;
using Content.Shared._NC.Vehicle.AV.Components;
using Content.Shared._NC.ZLevels.Core.Components;
using Content.Shared.Damage.Components;
using Content.Shared.Power.Components;
using Robust.Shared.Map;

namespace Content.Server._NC.Vehicle.AV.Systems;

/// <summary>
/// An anti-AV EMP burns out the electronics aboard: the lift fans and the flight computer are fried to the point
/// where they give nothing, the power network is knocked out, and the AV comes down like any AV without lift. The
/// burnt electronics spark and smoke for a few seconds; fans and the flight computer are welded back afterwards.
/// </summary>
public sealed partial class NCAVSystem
{
    [Dependency] private EmpSystem _emp = default!;

    /// <summary>Sparking bursts still to come on burnt electronics: when, and on which device.</summary>
    private readonly List<(TimeSpan At, EntityUid Device, EntityUid AV, bool Sound)> _burnouts = [];

    private readonly HashSet<MapId> _empMaps = [];
    private readonly List<EntityUid> _empDevices = [];

    /// <summary>
    /// Airborne AVs whose centre lies within <paramref name="range"/> tiles of a point, on its level or up to
    /// <paramref name="levelsAbove"/> levels over it.
    /// </summary>
    public void FindAirborneInRange(MapCoordinates origin, float range, int levelsAbove, List<EntityUid> result)
    {
        result.Clear();
        _empMaps.Clear();
        _empMaps.Add(origin.MapId);
        if (_maps.TryGetMap(origin.MapId, out var mapUid) && TryComp<NCZMapComponent>(mapUid, out var zMap))
        {
            for (var offset = 1; offset <= levelsAbove; offset++)
            {
                if (!_zLevels.TryMapOffset((mapUid.Value, zMap), offset, out _, out var above))
                    break;

                _empMaps.Add(above.MapId);
            }
        }

        var rangeSquared = range * range;
        foreach (var uid in _avs)
        {
            if (!TryComp<NCAVComponent>(uid, out var av) || !av.Airborne || !_gridQuery.TryComp(uid, out var grid))
                continue;

            var centre = _transform.ToMapCoordinates(new EntityCoordinates(uid, grid.LocalAABB.Center));
            if (_empMaps.Contains(centre.MapId) && (centre.Position - origin.Position).LengthSquared() <= rangeSquared)
                result.Add(uid);
        }
    }

    /// <summary>
    /// Burns out every piece of electronics bolted into the AV: fans and the flight computer are left dead, the power
    /// network and batteries are knocked out, and the burnt devices spark for a while.
    /// </summary>
    public void BurnOut(Entity<NCAVComponent?> ent, EntityUid? cause)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return;

        _empDevices.Clear();
        var children = Transform(ent).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (Transform(child).Anchored && IsElectronics(child))
                _empDevices.Add(child);
        }

        var now = _motionTiming.CurTime;
        var time = Math.Max(ent.Comp.EmpBurnoutTime, 0.1f);
        var bursts = Math.Max(ent.Comp.EmpBurnoutBursts, 1);
        foreach (var device in _empDevices)
        {
            // Fried, not just knocked out: a fan or a flight computer gives nothing until it is welded back.
            if (TryComp<NCAVLifterComponent>(device, out var lifter))
                BurnToBreak(device, lifter.BreakDamage);
            else if (TryComp<NCAVAvionicsComponent>(device, out var avionics))
                BurnToBreak(device, avionics.BreakDamage);

            _emp.TryEmpEffects(device, ent.Comp.EmpEnergy, ent.Comp.EmpDuration, cause);

            for (var i = 0; i < bursts; i++)
            {
                var at = now + TimeSpan.FromSeconds(_random.NextFloat(0f, time));
                _burnouts.Add((at, device, ent.Owner, i == 0));
            }
        }

        _audio.PlayPvs(ent.Comp.EmpPowerDownSound, ent);
    }

    private bool IsElectronics(EntityUid uid)
    {
        return HasComp<NCAVLifterComponent>(uid) || HasComp<NCAVAvionicsComponent>(uid) ||
               HasComp<ApcPowerReceiverComponent>(uid) || HasComp<BatteryComponent>(uid) ||
               HasComp<PowerSupplierComponent>(uid) || HasComp<ApcComponent>(uid);
    }

    /// <summary>Brings a device's structural damage up to the point where it stops working.</summary>
    private void BurnToBreak(EntityUid device, float breakDamage)
    {
        var current = TryComp<DamageableComponent>(device, out var damage)
            ? _damageable.GetTotalDamage((device, damage)).Float()
            : 0f;
        Damage(device, breakDamage - current);
    }

    private void UpdateBurnouts()
    {
        if (_burnouts.Count == 0)
            return;

        var now = _motionTiming.CurTime;
        for (var i = _burnouts.Count - 1; i >= 0; i--)
        {
            var burnout = _burnouts[i];
            if (burnout.At > now)
                continue;

            _burnouts.RemoveAt(i);
            if (TerminatingOrDeleted(burnout.Device) || !TryComp<NCAVComponent>(burnout.AV, out var av))
                continue;

            var where = Transform(burnout.Device).Coordinates;
            Spawn(av.EmpBurnoutEffect, where);
            if (burnout.Sound)
                _audio.PlayPvs(av.EmpBurnoutSound, where);
        }
    }
}
