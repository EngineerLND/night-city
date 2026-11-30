// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Content.Shared._NC.Vehicle.AV.Components;
using Content.Shared._NC.Vehicle.AV.Systems;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.Server._NC.Vehicle.AV.Systems;

/// <summary>
/// The anti-AV EMP emitter at work: armed and bolted down, it looks for an airborne AV within range, locks on,
/// charges and fires. The pulse burns out every AV in range at that moment, sends a wave out from the emitter and
/// throws the drained battery out of its slot.
/// </summary>
public sealed partial class NCAVEmpEmitterSystem : SharedNCAVEmpEmitterSystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private NCAVSystem _avs = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private readonly List<EntityUid> _targets = [];
    private readonly HashSet<MapId> _waveMaps = [];

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<NCAVEmpEmitterComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var emitter, out var xform))
        {
            if (!emitter.Enabled)
                continue;

            var ent = (uid, emitter);
            if (!xform.Anchored)
            {
                SetEnabled(ent, false);
                continue;
            }

            if (emitter.Charging)
            {
                if (now >= emitter.ChargeEnd)
                    Fire(ent);
                continue;
            }

            if (now < emitter.NextScan)
                continue;

            emitter.NextScan = now + emitter.ScanInterval;
            if (GetBattery(ent) == null)
                continue;

            _avs.FindAirborneInRange(_transform.GetMapCoordinates(uid, xform), emitter.Range, emitter.LevelsAbove, _targets);
            if (_targets.Count == 0)
                continue;

            SetCharging(ent, true, now + emitter.ChargeTime);
            Audio.PlayPvs(emitter.LockSound, uid);
        }
    }

    /// <summary>Fires the charged pulse: every AV in range now burns out, and the battery is spent.</summary>
    private void Fire(Entity<NCAVEmpEmitterComponent> ent)
    {
        SetCharging(ent, false, TimeSpan.Zero);
        if (GetBattery(ent) is not { } battery)
            return;

        var origin = _transform.GetMapCoordinates(ent);
        _avs.FindAirborneInRange(origin, ent.Comp.Range, ent.Comp.LevelsAbove, _targets);

        // The wave shows on the emitter's level and on every level an AV was hit on.
        _waveMaps.Clear();
        _waveMaps.Add(origin.MapId);
        foreach (var av in _targets)
        {
            _waveMaps.Add(_transform.GetMapId(av));
            _avs.BurnOut(av, ent);
        }

        foreach (var map in _waveMaps)
            SpawnWave(ent, new MapCoordinates(origin.Position, map));

        Audio.PlayPvs(ent.Comp.PulseSound, ent);

        // The drained battery is thrown out of the slot; a fresh one has to go in for the next pulse.
        var coordinates = Transform(ent).Coordinates;
        Del(battery);
        Spawn(ent.Comp.SpentBattery, coordinates);
        Audio.PlayPvs(ent.Comp.EjectSound, ent);
        UpdateAppearance(ent);
    }

    private void SpawnWave(Entity<NCAVEmpEmitterComponent> ent, MapCoordinates where)
    {
        var wave = Spawn(ent.Comp.Wave, where);
        var comp = EnsureComp<NCAVEmpWaveComponent>(wave);
        comp.Radius = ent.Comp.Range;
        comp.Start = _timing.CurTime;
        Dirty(wave, comp);
    }
}
