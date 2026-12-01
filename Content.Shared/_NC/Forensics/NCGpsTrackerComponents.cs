// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._NC.Forensics;

/// <summary>
/// A GPS tracker. Planted on a person or a vehicle it hides on them and reports where they are: to every receiver
/// paired with it and, for a police tracker, to the NCPD monitoring console. A bug sweeper finds and pulls it out.
/// </summary>
[RegisterComponent]
public sealed partial class NCGpsTrackerComponent : Component
{
    /// <summary>A police tracker also shows on the NCPD monitoring console.</summary>
    [DataField]
    public bool Police;

    [DataField]
    public TimeSpan PlantTime = TimeSpan.FromSeconds(3);

    /// <summary>The short code on its label and in the receivers' lists.</summary>
    [ViewVariables]
    public string Code = string.Empty;

    /// <summary>Who it is planted on, if anyone.</summary>
    [ViewVariables]
    public EntityUid? Host;
}

/// <summary>A handheld receiver: shows where each tracker paired with it is. A tracker is paired by touching it to the receiver.</summary>
[RegisterComponent]
public sealed partial class NCGpsReceiverComponent : Component
{
    [DataField]
    public int MaximumTrackers = 4;

    [ViewVariables]
    public List<EntityUid> Trackers = new();
}

/// <summary>A bug sweeper: run over a person or a vehicle, it finds the trackers hidden on them and pulls them out.</summary>
[RegisterComponent]
public sealed partial class NCBugSweeperComponent : Component
{
    [DataField]
    public TimeSpan SweepTime = TimeSpan.FromSeconds(5);
}

[Serializable, NetSerializable]
public sealed partial class NCGpsTrackerPlantDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class NCBugSweepDoAfterEvent : SimpleDoAfterEvent;
