// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._NC.Medical.Pharmacology;

/// <summary>How a compound changes what its user sees. Every effect runs from 0 (none) to 1 (full).</summary>
[Serializable, NetSerializable]
public enum NCDrugVisualEffect : byte
{
    /// <summary>The walls swim.</summary>
    Wobble,

    /// <summary>Colours cycle through the rainbow.</summary>
    Rainbow,

    /// <summary>Colour drains from the world.</summary>
    Desaturate,

    /// <summary>The edges of sight go dark.</summary>
    Tunnel,

    /// <summary>The world rushes towards the centre.</summary>
    RadialBlur,

    /// <summary>Colour fringes split around everything.</summary>
    Chromatic,

    /// <summary>The picture throbs with the heartbeat.</summary>
    Pulse,

    TintRed,
    TintBlue,
    TintGreen,
}

/// <summary>What a compound makes its user hear and believe. Only the user ever perceives a hallucination.</summary>
[Serializable, NetSerializable]
public enum NCDrugHallucination : byte
{
    /// <summary>Shots somewhere nearby.</summary>
    Gunfire,

    /// <summary>Voices that are not there.</summary>
    Whispers,

    /// <summary>Steps right behind.</summary>
    Footsteps,

    /// <summary>The certainty of being watched and followed.</summary>
    Paranoia,

    /// <summary>Waves of pure well-being.</summary>
    Elation,
}

/// <summary>
/// What the active compounds do to the user's sight. Sent to the owner only: nobody else sees through these eyes.
/// The client overlay eases towards these values, so a dose comes on and wears off smoothly.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class NCDrugVisualsComponent : Component
{
    public override bool SendOnlyToOwner => true;

    [DataField, AutoNetworkedField]
    public Dictionary<NCDrugVisualEffect, float> Intensities = new();
}
