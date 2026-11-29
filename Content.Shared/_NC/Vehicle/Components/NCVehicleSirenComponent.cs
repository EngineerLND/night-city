// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared._NC.Vehicle.Components;

/// <summary>
/// Emergency light bar and siren switched from the driver's controls. The flashing lamps are an animated RSI state
/// on the vehicle's own sprite; the looping siren entity stays server-owned.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(raiseAfterAutoHandleState: true)]
public sealed partial class NCVehicleSirenComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Active;

    [DataField(required: true)]
    public SoundSpecifier Sound = default!;

    /// <summary>Animated light-bar state in the vehicle's RSI.</summary>
    [DataField]
    public string State = "siren";

    /// <summary>Battery draw while the lights and siren run, in amperes.</summary>
    [DataField]
    public float Amps = 8;
}

/// <summary>Raised on the vehicle whenever its siren is switched on or off.</summary>
[ByRefEvent]
public readonly record struct NCVehicleSirenChangedEvent(bool Active);
