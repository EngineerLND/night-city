// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Content.Shared.DoAfter;
using Robust.Shared.Audio;
using Robust.Shared.Serialization;

namespace Content.Shared._NC.Housing;

/// <summary>
/// A lockpick: opens a locked property door quietly and slowly. The lock stays whole, the door is simply unlocked.
/// An attempt can fail, and a pick can snap.
/// </summary>
[RegisterComponent]
public sealed partial class NCLockpickComponent : Component
{
    [DataField]
    public TimeSpan Time = TimeSpan.FromSeconds(20);

    /// <summary>Chance an attempt that runs its full time opens the lock.</summary>
    [DataField]
    public float SuccessChance = 0.6f;

    /// <summary>Chance the pick snaps on a failed attempt.</summary>
    [DataField]
    public float BreakChance = 0.3f;

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/Items/screwdriver.ogg");
}

/// <summary>
/// A police door ram: loud and quick. Every blow is heard down the corridor, and after enough of them the lock gives
/// way and stays broken until the tenant has the locks changed.
/// </summary>
[RegisterComponent]
public sealed partial class NCDoorRamComponent : Component
{
    [DataField]
    public TimeSpan BlowTime = TimeSpan.FromSeconds(2.5);

    [DataField]
    public int Blows = 3;

    [DataField]
    public SoundSpecifier BlowSound = new SoundCollectionSpecifier("MetalSlam");

    [DataField]
    public SoundSpecifier BreakSound = new SoundCollectionSpecifier("MetalBreak");
}

[Serializable, NetSerializable]
public sealed partial class NCLockpickDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class NCDoorRamDoAfterEvent : SimpleDoAfterEvent;
