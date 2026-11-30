// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

namespace Content.Server._NC.Forensics;

/// <summary>
/// A gun's serial number and who it is registered to. Given the first time the gun is fired, scanned or
/// registered; a gun bought in a legal shop or issued with a job is registered to that person, a black market gun
/// is not.
/// </summary>
[RegisterComponent]
public sealed partial class NCWeaponSerialComponent : Component
{
    [ViewVariables]
    public string Serial = string.Empty;

    /// <summary>The person the gun is registered to, by name.</summary>
    [ViewVariables]
    public string? RegisteredTo;

    /// <summary>Where the registration came from: the shop that sold it or the job that issued it.</summary>
    [ViewVariables]
    public string? RegisteredBy;
}

/// <summary>A spent casing carries the marks of the gun that fired it: firing pin, extractor and breech face.</summary>
[RegisterComponent]
public sealed partial class NCSpentCasingComponent : Component
{
    [ViewVariables]
    public string Serial = string.Empty;

    [ViewVariables]
    public TimeSpan FiredAt;
}

/// <summary>The casings a forensic scanner has read, so it can match a gun scanned later.</summary>
[RegisterComponent]
public sealed partial class NCBallisticMemoryComponent : Component
{
    [ViewVariables]
    public HashSet<string> CasingSerials = new();
}

/// <summary>
/// Evidence placed by a job: a gun or a casing with a set serial number, optionally on the weapon register under
/// a holder, so a story can lead from a casing at a scene to a name in the records.
/// </summary>
[RegisterComponent]
public sealed partial class NCPresetBallisticsComponent : Component
{
    [DataField(required: true)]
    public string Serial = string.Empty;

    /// <summary>Who the serial is registered to; none leaves it off the register.</summary>
    [DataField]
    public LocId? Holder;

    [DataField]
    public LocId? Issuer;

    /// <summary>The weapon's name in the register; the entity's own name for a gun.</summary>
    [DataField]
    public LocId? Weapon;

    /// <summary>A casing: how long ago it was fired when it appears.</summary>
    [DataField]
    public TimeSpan FiredAgo = TimeSpan.FromMinutes(20);
}

/// <summary>One line of the round's weapon register.</summary>
public sealed record NCWeaponRegistration(string Serial, string Weapon, string Holder, string Issuer);
