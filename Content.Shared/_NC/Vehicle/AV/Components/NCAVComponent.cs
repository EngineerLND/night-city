// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using System.Numerics;
using Content.Shared.Physics;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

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

    /// <summary>Downward acceleration of an AV whose fans cannot hold it, at no lift at all, in levels per second squared.</summary>
    [DataField]
    public float FallAcceleration = 2.5f;

    /// <summary>Fastest an AV with too little lift falls, in levels per second.</summary>
    [DataField]
    public float MaxFallSpeed = 6f;

    /// <summary>
    /// Seconds a falling AV with no lift at all takes for each whole level it drops through, crossing included. The
    /// drop to the floor of the level it was flying on is as fast as before; from the first level boundary on it
    /// falls at this pace, and the impact still counts the full height it fell.
    /// </summary>
    [DataField]
    public float FallLevelTime = 5f;

    /// <summary>Levels fallen since the fans lost the AV, weighted by the share of lift missing, for the impact.</summary>
    [ViewVariables]
    public float FallDistance;

    /// <summary>Whether the falling AV has dropped through a level boundary, and so falls at <see cref="FallLevelTime"/>.</summary>
    [ViewVariables]
    public bool FallThroughLevels;

    /// <summary>Share of the air drag a wreck with no lift at all still feels: it keeps its way much longer.</summary>
    [DataField]
    public float FallDragFactor = 0.3f;

    /// <summary>
    /// Speed the hull lurches to when its lift goes, along its way or, from a hover, any way at all, in tiles per
    /// second. A faster AV keeps its own speed.
    /// </summary>
    [DataField]
    public float FallLurchSpeed = 3f;

    /// <summary>Yaw a falling AV spins up to with no lift at all, in radians per second.</summary>
    [DataField]
    public float FallSpinRate = 2.4f;

    /// <summary>How quickly a falling AV starts to spin, in radians per second squared.</summary>
    [DataField]
    public float FallSpinAcceleration = 1.2f;

    /// <summary>Impact speed from which coming down is a crash: the people aboard and under it are hurt, in levels per second.</summary>
    [DataField]
    public float CrashImpactSpeed = 2f;

    /// <summary>Trauma for each person aboard per level per second of impact speed above <see cref="HardLandingSpeed"/>.</summary>
    [DataField]
    public float CrashOccupantTrauma = 20f;

    /// <summary>Structural damage to the avionics per level per second of crash impact speed above <see cref="HardLandingSpeed"/>.</summary>
    [DataField]
    public float CrashImpactAvionicsDamage = 30f;

    /// <summary>Impact speed from which the wreck explodes, in levels per second.</summary>
    [DataField]
    public float ExplodeImpactSpeed = 4f;

    [DataField]
    public string CrashExplosionType = "Default";

    /// <summary>Total intensity of the wreck's explosion with full tanks; an empty AV still burns at half of it.</summary>
    [DataField]
    public float CrashExplosionIntensity = 60f;

    [DataField]
    public float CrashExplosionSlope = 3f;

    [DataField]
    public float CrashExplosionMaxTile = 10f;

    /// <summary>Share of the damage the outer walls, windows and doors take that goes through to a fan or the fuel tank.</summary>
    [DataField]
    public float PlatingTransfer = 0.35f;

    /// <summary>Chance that damage going through the plating reaches the fuel tank rather than a fan.</summary>
    [DataField]
    public float PlatingTankChance = 0.1f;

    /// <summary>Whether the fans are too weak to hold the AV in the air.</summary>
    [AutoNetworkedField]
    public bool Falling;

    [DataField]
    public SoundSpecifier CrashSound = new SoundPathSpecifier("/Audio/_NC/Vehicle/AV/av_crash.ogg",
        AudioParams.Default.WithVolume(4f).WithMaxDistance(32f));

    /// <summary>Stall warning heard aboard while the AV is falling.</summary>
    [DataField]
    public SoundSpecifier StallAlarmSound = new SoundPathSpecifier("/Audio/_NC/Vehicle/AV/av_stall_alarm.ogg",
        AudioParams.Default.WithVolume(-1f).WithMaxDistance(20f).WithLoop(true));

    /// <summary>Sparks and smoke drawn on each piece of electronics an EMP burns out.</summary>
    [DataField]
    public EntProtoId EmpBurnoutEffect = "NCAVEmpBurnout";

    /// <summary>How long the burnt electronics keep sparking after an EMP, in seconds.</summary>
    [DataField]
    public float EmpBurnoutTime = 3f;

    /// <summary>Sparking bursts on each piece of electronics over <see cref="EmpBurnoutTime"/>.</summary>
    [DataField]
    public int EmpBurnoutBursts = 3;

    /// <summary>Crackle of one piece of electronics burning out.</summary>
    [DataField]
    public SoundSpecifier EmpBurnoutSound = new SoundPathSpecifier("/Audio/_NC/Vehicle/AV/av_emp_burnout.ogg",
        AudioParams.Default.WithVolume(-2f).WithMaxDistance(14f).WithVariation(0.15f));

    /// <summary>The whole AV losing power at once: turbines and screens winding down.</summary>
    [DataField]
    public SoundSpecifier EmpPowerDownSound = new SoundPathSpecifier("/Audio/_NC/Vehicle/AV/av_emp_powerdown.ogg",
        AudioParams.Default.WithVolume(2f).WithMaxDistance(32f));

    /// <summary>Energy an EMP drains from each battery aboard, in joules.</summary>
    [DataField]
    public float EmpEnergy = 1000000f;

    /// <summary>How long the APC and other EMP-sensitive machines aboard stay knocked out.</summary>
    [DataField]
    public TimeSpan EmpDuration = TimeSpan.FromSeconds(90);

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
