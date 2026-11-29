// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Numerics;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server._NC.Vehicle.AV.Components;

/// <summary>
/// A gunner console working the AV's nose cannon: whoever sits at it with the crew's access gets the controls, and
/// each shot sends a 30 mm shell from the muzzle to where they click, on this level or the one below.
/// </summary>
[RegisterComponent]
public sealed partial class NCAVCannonComponent : Component
{
    /// <summary>The cannon muzzle in the AV grid's local coordinates.</summary>
    [DataField]
    public Vector2 Muzzle = new(0.5f, 6.3f);

    [DataField]
    public EntProtoId Controls = "NCAVCannonControls";

    [DataField]
    public EntProtoId Tracer = "NCAVCannonTracer";

    [DataField]
    public EntProtoId AmmoBox = "NCAVCannonAmmoBox";

    [DataField]
    public int Ammo = 90;

    [DataField]
    public int MaxAmmo = 90;

    /// <summary>Farthest a shell flies, in tiles.</summary>
    [DataField]
    public float Range = 28f;

    /// <summary>Shell speed, in tiles per second.</summary>
    [DataField]
    public float ShellSpeed = 40f;

    /// <summary>Extra flight time of a shell sent down to the level below, in seconds.</summary>
    [DataField]
    public float DropTime = 0.35f;

    /// <summary>How far the gunner may leave the console before they let go of the controls, in tiles.</summary>
    [DataField]
    public float GunnerRange = 1.5f;

    [DataField]
    public string ExplosionType = "Default";

    [DataField]
    public float ExplosionIntensity = 14f;

    [DataField]
    public float ExplosionSlope = 4f;

    [DataField]
    public float ExplosionMaxTile = 5f;

    [DataField]
    public SoundSpecifier FireSound = new SoundPathSpecifier("/Audio/_NC/Vehicle/AV/av_cannon.ogg");

    [DataField]
    public SoundSpecifier EmptySound = new SoundPathSpecifier("/Audio/Weapons/Guns/Empty/empty.ogg");

    [ViewVariables]
    public EntityUid? Gunner;

    [ViewVariables]
    public EntityUid? HeldControls;
}
