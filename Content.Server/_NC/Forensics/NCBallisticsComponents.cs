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
