// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._NC.Forensics;

/// <summary>
/// An evidence bag. The first thing put in seals it: the bag records who sealed it, where and when, and from then
/// on taking anything out breaks the seal for good. A sealed, unbroken bag is evidence a case can rest on.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class NCEvidenceBagComponent : Component
{
    [DataField, AutoNetworkedField]
    public NCEvidenceSealState State = NCEvidenceSealState.Open;

    [DataField, AutoNetworkedField]
    public string? SealedBy;

    [DataField, AutoNetworkedField]
    public string? SealedWhere;

    /// <summary>Round time the bag was sealed, as shown on the label.</summary>
    [DataField, AutoNetworkedField]
    public TimeSpan SealedAt;

    /// <summary>What went into the bag, by name, as written on the label.</summary>
    [DataField, AutoNetworkedField]
    public string? Contents;
}

[Serializable, NetSerializable]
public enum NCEvidenceSealState : byte
{
    Open,
    Sealed,
    Broken,
}

[Serializable, NetSerializable]
public enum NCEvidenceBagVisuals : byte
{
    State,
}
