// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Content.Shared.Weapons.Ranged;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;

namespace Content.Server._NC.Combat.Guns;

/// <summary>
/// The single owner of the gun-fired event for NC systems: gunshot sensors, ballistics and whatever else needs
/// to know a gun went off listen to <see cref="NCGunFiredEvent"/> instead of each subscribing to the gun.
/// </summary>
public sealed partial class NCGunFiredRelaySystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GunComponent, GunShotEvent>(OnGunShot);
    }

    private void OnGunShot(Entity<GunComponent> ent, ref GunShotEvent args)
    {
        RaiseLocalEvent(new NCGunFiredEvent(ent.Owner, args.User, args.Ammo));
    }
}

/// <summary>Broadcast after a gun fired: who fired it and what came out of it.</summary>
public sealed class NCGunFiredEvent(EntityUid gun, EntityUid user, List<(EntityUid? Uid, IShootable Shootable)> ammo)
    : EntityEventArgs
{
    public readonly EntityUid Gun = gun;
    public readonly EntityUid User = user;
    public readonly List<(EntityUid? Uid, IShootable Shootable)> Ammo = ammo;
}
