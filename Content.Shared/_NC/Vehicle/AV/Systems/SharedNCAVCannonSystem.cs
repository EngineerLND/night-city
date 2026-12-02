// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using Content.Shared._NC.Vehicle.AV.Components;
using Content.Shared.Interaction.Events;
using Content.Shared.Popups;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Map;

namespace Content.Shared._NC.Vehicle.AV.Systems;

/// <summary>
/// The gun system only reads the gunner's clicks: every shot attempt of the cannon controls is cancelled here, so no
/// bullet leaves the gunner's hands, and the server fires the AV's cannon at the clicked point instead.
/// </summary>
public abstract partial class SharedNCAVCannonSystem : EntitySystem
{
    [Dependency] protected SharedPopupSystem Popup = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<NCAVCannonControlsComponent, AttemptShootEvent>(OnAttemptShoot);
        SubscribeLocalEvent<NCAVCannonControlsComponent, UseInHandEvent>(OnUseInHand);
    }

    private void OnAttemptShoot(Entity<NCAVCannonControlsComponent> ent, ref AttemptShootEvent args)
    {
        args.Cancelled = true;
        if (TryComp<GunComponent>(ent, out var gun) && gun.ShootCoordinates is { } target)
            FireCannon(ent, args.User, target);
    }

    private void OnUseInHand(Entity<NCAVCannonControlsComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        // Own level, then down, then up, then back to the own level.
        ent.Comp.Level = ent.Comp.Level switch
        {
            0 => -1,
            < 0 => 1,
            _ => 0,
        };
        Dirty(ent);
        var message = ent.Comp.Level switch
        {
            < 0 => "nc-av-cannon-mode-below",
            > 0 => "nc-av-cannon-mode-above",
            _ => "nc-av-cannon-mode-level",
        };
        Popup.PopupClient(Loc.GetString(message), args.User, args.User);
    }

    /// <summary>Fires the cannon of the controls' console at a point; only the server does anything.</summary>
    protected virtual void FireCannon(Entity<NCAVCannonControlsComponent> controls, EntityUid gunner, EntityCoordinates target)
    {
    }
}
