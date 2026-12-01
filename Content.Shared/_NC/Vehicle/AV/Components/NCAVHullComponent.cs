// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._NC.Vehicle.AV.Components;

/// <summary>
/// The outside model of an AV, parented to the centre of its grid. Everyone outside sees the roof; whoever stands on
/// the AV's grid sees the cabin instead. Clicking the hull from outside opens or closes the side shutters for anyone
/// the hull's access reader lets in.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class NCAVHullComponent : Component
{
    /// <summary>How far, in tiles, someone may stand from the hull's edge to work the shutters from outside.</summary>
    [DataField]
    public float ShutterRange = 1.5f;
}

/// <summary>A side shutter of an AV: opened together with the others from the hull or the cabin button.</summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class NCAVShutterComponent : Component;

[Serializable, NetSerializable]
public enum NCAVHullLayers : byte
{
    Roof,
    DoorLeft,
    DoorRight,
}
