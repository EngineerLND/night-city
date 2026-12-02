// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Robust.Shared.GameStates;

namespace Content.Shared._NC.Vehicle.AV.Components;

/// <summary>
/// The visible wave of an anti-AV EMP pulse: the client grows it from the emitter out to <see cref="Radius"/> over
/// <see cref="Duration"/> and fades it as it goes.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class NCAVEmpWaveComponent : Component
{
    /// <summary>How far the wave front travels, in tiles.</summary>
    [DataField, AutoNetworkedField]
    public float Radius = 50f;

    /// <summary>How long the front takes to reach <see cref="Radius"/>, in seconds.</summary>
    [DataField, AutoNetworkedField]
    public float Duration = 1.2f;

    /// <summary>When the pulse went off.</summary>
    [DataField, AutoNetworkedField]
    public TimeSpan Start;

    /// <summary>Radius of the ring drawn in the wave texture at scale 1, in tiles.</summary>
    [DataField]
    public float TextureRadius = 3.75f;
}

/// <summary>Sprite layers of the EMP wave.</summary>
public enum NCAVEmpWaveLayers : byte
{
    Flash,
    Ring,
    Echo,
}
