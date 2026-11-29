// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using System.Numerics;
using Content.Shared.Physics;
using Robust.Shared.GameStates;

using Robust.Shared.Audio;

namespace Content.Shared._NC.Vehicle.AV.Components;

/// <summary>
/// Marks a shuttle grid as an AV and stores its prototype-tunable flight state.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class NCAVComponent : Component
{
    /// <summary>Maximum vertical speed, measured in Z-levels per second.</summary>
    [DataField, AutoNetworkedField]
    public float MaxVerticalSpeed = 1.5f;

    /// <summary>How quickly vertical velocity approaches the pilot's requested speed.</summary>
    [DataField, AutoNetworkedField]
    public float VerticalResponse = 4f;

    /// <summary>Downward acceleration when the lift fans cannot hold the AV.</summary>
    [DataField, AutoNetworkedField]
    public float Gravity = 9.81f;

    /// <summary>Maximum horizontal speed while airborne, measured in tiles per second.</summary>
    [DataField]
    public float MaxPlanarSpeed = 18f;

    /// <summary>Horizontal acceleration supplied by vectored lift, measured in tiles per second squared.</summary>
    [DataField]
    public float PlanarAcceleration = 7f;

    /// <summary>Automatic horizontal stabilization when the pilot releases movement input.</summary>
    [DataField]
    public float PlanarDeceleration = 5f;

    /// <summary>Maximum rotation speed while airborne, measured in radians per second.</summary>
    [DataField]
    public float MaxAngularSpeed = 1.5f;

    /// <summary>Rotation acceleration supplied by vectored lift, measured in radians per second squared.</summary>
    [DataField]
    public float AngularAcceleration = 3f;

    /// <summary>Static collision layers treated as solid flight obstacles.</summary>
    [DataField]
    public CollisionGroup ObstacleCollisionMask = CollisionGroup.FullTileMask;

    /// <summary>Inset applied to each occupied grid tile during flight collision sweeps.</summary>
    [DataField]
    public float CollisionInset = 0.03f;

    /// <summary>Maximum distance between collision samples, measured in tiles.</summary>
    [DataField]
    public float CollisionSweepStep = 0.25f;

    /// <summary>Maximum world-space displacement of the projected flight shadow.</summary>
    [DataField, AutoNetworkedField]
    public Vector2 FlightShadowOffset = new(0.45f, -0.45f);

    /// <summary>Color of the projected flight shadow.</summary>
    [DataField, AutoNetworkedField]
    public Color FlightShadowColor = Color.FromHex("#02070ACC");

    /// <summary>Color of the lift wash shown beneath the AV.</summary>
    [DataField, AutoNetworkedField]
    public Color FlightGlowColor = Color.FromHex("#2AD9D0");

    /// <summary>Maximum opacity of the lift wash.</summary>
    [DataField, AutoNetworkedField]
    public float FlightGlowAlpha = 0.14f;

    /// <summary>Share of forward thrust available sideways (vectored lift is weaker across the hull).</summary>
    [DataField]
    public float StrafeFactor = 0.55f;

    /// <summary>Share of forward thrust available backwards.</summary>
    [DataField]
    public float ReverseFactor = 0.45f;

    /// <summary>How quickly sideways drift turns into the heading, per second; lower slides more in turns.</summary>
    [DataField]
    public float SideSlipDamping = 1.1f;

    /// <summary>Light stabilisation with the stick released, in tiles per second squared.</summary>
    [DataField]
    public float IdleDamping = 1.2f;

    /// <summary>How quickly yaw dies down with the rudder released, in radians per second squared.</summary>
    [DataField]
    public float AngularDamping = 1.6f;

    /// <summary>Fuel burnt per second of flight at full load, in reagent units.</summary>
    [DataField]
    public float FuelPerSecond = 0.35f;

    /// <summary>Structural wear each powered lift fan takes per second of flight.</summary>
    [DataField]
    public float FanWearPerSecond = 0.02f;

    /// <summary>Speed lost against an obstacle that starts to damage the AV, in tiles per second.</summary>
    [DataField]
    public float CrashSpeed = 5f;

    /// <summary>Structural damage to a lift fan per tile per second of crash speed above <see cref="CrashSpeed"/>.</summary>
    [DataField]
    public float CrashFanDamage = 9f;

    /// <summary>Structural damage to the avionics per tile per second of crash speed above <see cref="CrashSpeed"/>.</summary>
    [DataField]
    public float CrashAvionicsDamage = 4f;

    /// <summary>Descent rate at touchdown above which the landing is hard, in levels per second.</summary>
    [DataField]
    public float HardLandingSpeed = 0.9f;

    /// <summary>Structural damage to every lift fan per level per second of hard-landing speed.</summary>
    [DataField]
    public float HardLandingDamage = 70f;

    /// <summary>Fuel left, as a share of the tanks' capacity (1 without a tank).</summary>
    [AutoNetworkedField]
    public float Fuel = 1f;

    /// <summary>Average condition of the lift fans, 0 to 1.</summary>
    [AutoNetworkedField]
    public float FanCondition = 1f;

    /// <summary>Lift fans still giving lift, and all lift fans aboard.</summary>
    [AutoNetworkedField]
    public int FansWorking;

    [AutoNetworkedField]
    public int FansTotal;

    /// <summary>Condition of the avionics, 0 to 1 (1 without a flight computer).</summary>
    [AutoNetworkedField]
    public float Avionics = 1f;

    /// <summary>Lift fans and turbine while airborne; louder with speed and climbing.</summary>
    [DataField]
    public SoundSpecifier HoverSound = new SoundPathSpecifier("/Audio/_NC/Vehicle/AV/av_hover_loop.ogg",
        AudioParams.Default.WithVolume(-3f).WithMaxDistance(28f).WithLoop(true));

    [DataField]
    public SoundSpecifier SpoolUpSound = new SoundPathSpecifier("/Audio/_NC/Vehicle/AV/av_spool_up.ogg",
        AudioParams.Default.WithVolume(-1f).WithMaxDistance(28f));

    [DataField]
    public SoundSpecifier SpoolDownSound = new SoundPathSpecifier("/Audio/_NC/Vehicle/AV/av_spool_down.ogg",
        AudioParams.Default.WithVolume(-2f).WithMaxDistance(28f));

    [DataField]
    public SoundSpecifier TouchdownSound = new SoundPathSpecifier("/Audio/_NC/Vehicle/AV/av_touchdown.ogg",
        AudioParams.Default.WithMaxDistance(18f));

    /// <summary>Trauma dealt to someone the AV sets down on.</summary>
    [DataField]
    public float CrushTrauma = 55f;

    /// <summary>Whether the grid is currently using flight physics.</summary>
    [AutoNetworkedField]
    public bool Airborne;

    /// <summary>Fractional height between the current Z-level and the level above it.</summary>
    [AutoNetworkedField]
    public float Height;

    /// <summary>Current vertical velocity in Z-levels per second.</summary>
    [AutoNetworkedField]
    public float VerticalVelocity;

    /// <summary>Total powered lift currently available to this AV.</summary>
    [AutoNetworkedField]
    public float AvailableLift;

    /// <summary>Whether the last attempt to touch down was rejected by terrain or an obstacle.</summary>
    [AutoNetworkedField]
    public bool LandingBlocked;
}
