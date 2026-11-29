// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Content.Server.Electrocution;
using Content.Shared._NC.Combat.Hazards;
using Content.Shared.Atmos.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.StepTrigger.Systems;
using Content.Shared.Stunnable;
using Content.Shared.Tools.Systems;
using Robust.Server.Audio;
using Robust.Shared.Timing;

namespace Content.Server._NC.Combat.Hazards;

/// <summary>
/// Hot Zone and trap hazards: harmful air, ruins that come down, sinkholes, live floor plates and blade arms.
/// Traps can be made safe one by one with a multitool or all at once from their network's control panel.
/// </summary>
public sealed partial class NCHazardSystem : EntitySystem
{
    private static readonly string[] DisarmQualities = [SharedToolSystem.PulseQuality];

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private ElectrocutionSystem _electrocution = default!;
    [Dependency] private SharedToolSystem _tools = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private AudioSystem _audio = default!;

    private readonly HashSet<Entity<MobStateComponent>> _mobs = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<NCPitfallComponent, StepTriggeredOffEvent>(OnPitfallStep);
        SubscribeLocalEvent<NCPitfallComponent, StepTriggerAttemptEvent>(OnStepAttempt);
        SubscribeLocalEvent<NCShockTrapComponent, StepTriggeredOffEvent>(OnShockStep);
        SubscribeLocalEvent<NCShockTrapComponent, StepTriggerAttemptEvent>(OnStepAttempt);
        SubscribeLocalEvent<NCTrapComponent, InteractUsingEvent>(OnTrapInteractUsing);
        SubscribeLocalEvent<NCTrapComponent, NCTrapDisarmDoAfterEvent>(OnTrapDisarmed);
        SubscribeLocalEvent<NCTrapComponent, ExaminedEvent>(OnTrapExamined);
        SubscribeLocalEvent<NCTrapControlComponent, ActivateInWorldEvent>(OnControlActivated);
        SubscribeLocalEvent<NCTrapControlComponent, NCTrapControlHackDoAfterEvent>(OnControlHacked);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var now = _timing.CurTime;
        UpdateZones(now);
        UpdateCollapses(now);
        UpdateBlades(now);
    }

    #region Air

    private void UpdateZones(TimeSpan now)
    {
        var query = EntityQueryEnumerator<NCHazardZoneComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var zone, out var xform))
        {
            if (now < zone.NextTick)
                continue;

            zone.NextTick = now + zone.Interval;
            _mobs.Clear();
            _lookup.GetEntitiesInRange(xform.Coordinates, zone.Radius, _mobs);
            foreach (var mob in _mobs)
            {
                if (_mobState.IsDead(mob))
                    continue;

                var factor = IsMasked(mob) ? zone.MaskedFactor : 1f;
                if (factor <= 0f)
                    continue;

                _damageable.TryChangeDamage(mob.Owner, zone.Damage * factor, interruptsDoAfters: false, origin: uid);
                if (zone.Warning is { } warning && zone.Warned.Add(mob))
                    _popup.PopupEntity(Loc.GetString(warning), mob, mob, PopupType.MediumCaution);
            }
        }
    }

    /// <summary>A breath mask or gas mask on the face keeps the worst of the air out.</summary>
    private bool IsMasked(EntityUid mob)
    {
        return _inventory.TryGetSlotEntity(mob, "mask", out var mask) && HasComp<BreathToolComponent>(mask);
    }

    #endregion

    #region Collapses

    private void UpdateCollapses(TimeSpan now)
    {
        var query = EntityQueryEnumerator<NCCollapseHazardComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var collapse, out var xform))
        {
            if (collapse.Spent || now < collapse.ArmedAt)
                continue;

            _mobs.Clear();
            _lookup.GetEntitiesInRange(xform.Coordinates, collapse.Radius, _mobs);
            if (collapse.FallsAt == null)
            {
                if (!AnyoneAlive(_mobs))
                    continue;

                // Somebody walked under it: it creaks, and they have a moment to get clear.
                collapse.FallsAt = now + collapse.Warning;
                _audio.PlayPvs(collapse.CreakSound, uid);
                foreach (var mob in _mobs)
                {
                    _popup.PopupEntity(Loc.GetString("nc-hazard-collapse-warning"), mob, mob, PopupType.LargeCaution);
                }

                continue;
            }

            if (now < collapse.FallsAt)
                continue;

            collapse.FallsAt = null;
            _audio.PlayPvs(collapse.FallSound, uid);
            foreach (var mob in _mobs)
            {
                if (_mobState.IsDead(mob))
                    continue;

                _damageable.TryChangeDamage(mob.Owner, collapse.Damage, origin: uid);
                _stun.TryKnockdown(mob.Owner, collapse.Knockdown);
                _popup.PopupEntity(Loc.GetString("nc-hazard-collapse-hit"), mob, mob, PopupType.LargeCaution);
            }

            if (collapse.Rubble is { } rubble)
                Spawn(rubble, xform.Coordinates);

            if (collapse.Rearm <= TimeSpan.Zero)
                collapse.Spent = true;
            else
                collapse.ArmedAt = now + collapse.Rearm;
        }
    }

    private bool AnyoneAlive(HashSet<Entity<MobStateComponent>> mobs)
    {
        foreach (var mob in mobs)
        {
            if (!_mobState.IsDead(mob))
                return true;
        }

        return false;
    }

    #endregion

    #region Floor traps

    private void OnStepAttempt<T>(Entity<T> ent, ref StepTriggerAttemptEvent args) where T : IComponent
    {
        if (TryComp<NCTrapComponent>(ent, out var trap) && trap.Disarmed)
            return;

        args.Continue = true;
    }

    private void OnPitfallStep(Entity<NCPitfallComponent> ent, ref StepTriggeredOffEvent args)
    {
        if (!HasComp<MobStateComponent>(args.Tripper))
            return;

        _audio.PlayPvs(ent.Comp.FallSound, ent);
        _damageable.TryChangeDamage(args.Tripper, ent.Comp.Damage, origin: ent);
        _stun.TryKnockdown(args.Tripper, ent.Comp.Knockdown);
        _popup.PopupEntity(Loc.GetString("nc-hazard-pitfall"), args.Tripper, args.Tripper, PopupType.LargeCaution);
    }

    private void OnShockStep(Entity<NCShockTrapComponent> ent, ref StepTriggeredOffEvent args)
    {
        if (TryComp<NCTrapComponent>(ent, out var trap) && trap.Disarmed)
            return;

        _electrocution.TryDoElectrocution(args.Tripper, ent, ent.Comp.ShockDamage, ent.Comp.ShockTime, true);
    }

    #endregion

    #region Blades

    private void UpdateBlades(TimeSpan now)
    {
        var query = EntityQueryEnumerator<NCBladeTrapComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var blade, out var xform))
        {
            if (now < blade.NextSwing || TryComp<NCTrapComponent>(uid, out var trap) && trap.Disarmed)
                continue;

            _mobs.Clear();
            _lookup.GetEntitiesInRange(xform.Coordinates, blade.Reach, _mobs);
            if (!AnyoneAlive(_mobs))
                continue;

            blade.NextSwing = now + blade.Interval;
            _audio.PlayPvs(blade.SwingSound, uid);
            foreach (var mob in _mobs)
            {
                if (!_mobState.IsDead(mob))
                    _damageable.TryChangeDamage(mob.Owner, blade.Damage, origin: uid);
            }
        }
    }

    #endregion

    #region Disarming

    private void OnTrapExamined(Entity<NCTrapComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange)
            args.PushMarkup(Loc.GetString(ent.Comp.Disarmed ? "nc-hazard-trap-disarmed" : "nc-hazard-trap-live"));
    }

    private void OnTrapInteractUsing(Entity<NCTrapComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || ent.Comp.Disarmed || !_tools.HasQuality(args.Used, SharedToolSystem.PulseQuality))
            return;

        args.Handled = _tools.UseTool(args.Used, args.User, ent, ent.Comp.DisarmTime, DisarmQualities,
            new NCTrapDisarmDoAfterEvent(), out _);
    }

    private void OnTrapDisarmed(Entity<NCTrapComponent> ent, ref NCTrapDisarmDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;
        ent.Comp.Disarmed = true;
        _popup.PopupEntity(Loc.GetString("nc-hazard-trap-disarm-done"), ent, args.User);
    }

    private void OnControlActivated(Entity<NCTrapControlComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex)
            return;

        args.Handled = true;
        if (ent.Comp.Hacked)
        {
            _popup.PopupEntity(Loc.GetString("nc-hazard-control-already"), ent, args.User);
            return;
        }

        if (_doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, ent.Comp.HackTime,
                new NCTrapControlHackDoAfterEvent(), ent, ent)
            {
                BreakOnMove = true,
                BreakOnDamage = true,
                NeedHand = true,
            }))
        {
            _popup.PopupEntity(Loc.GetString("nc-hazard-control-hacking"), ent, args.User);
        }
    }

    private void OnControlHacked(Entity<NCTrapControlComponent> ent, ref NCTrapControlHackDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;
        ent.Comp.Hacked = true;
        var query = EntityQueryEnumerator<NCTrapComponent>();
        while (query.MoveNext(out _, out var trap))
        {
            if (trap.Network == ent.Comp.Network)
                trap.Disarmed = true;
        }

        _popup.PopupEntity(Loc.GetString("nc-hazard-control-hacked"), ent, args.User);
    }

    #endregion
}
