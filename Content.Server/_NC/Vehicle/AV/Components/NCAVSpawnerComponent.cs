// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Numerics;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._NC.Vehicle.AV.Components;

/// <summary>
/// Places a ready AV: loads its cabin grid centred on the spawner and facing its way, puts the hull model on it and
/// marks its side shutters, then deletes itself. Admins spawn it from the menu and mappers put it on landing pads.
/// </summary>
[RegisterComponent]
public sealed partial class NCAVSpawnerComponent : Component
{
    [DataField(required: true)]
    public ResPath Grid;

    [DataField(required: true)]
    public EntProtoId Hull;

    /// <summary>Centre of the cabin footprint in the grid file's local coordinates.</summary>
    [DataField]
    public Vector2 Center = new(0.5f, 1f);

    /// <summary>Extra fittings of this model, such as a gunner console, placed in the cabin after loading.</summary>
    [DataField]
    public List<NCAVSpawnerExtra> Extras = new();

    /// <summary>Doors in the grid file that are the side shutters.</summary>
    [DataField]
    public List<EntProtoId> Shutters = new() { "BlastDoor" };
}

[DataDefinition]
public sealed partial class NCAVSpawnerExtra
{
    [DataField(required: true)]
    public EntProtoId Prototype;

    /// <summary>Position in the grid file's local coordinates.</summary>
    [DataField(required: true)]
    public Vector2 Position;

    [DataField]
    public Angle Rotation;
}
