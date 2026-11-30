// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._NC.Combat.Hazards;

/// <summary>
/// Air that hurts: toxic ash, carbon splinter dust, a drifting nanite fog. Everyone breathing inside the radius
/// takes damage every interval; a breath mask or gas mask cuts it down.
/// </summary>
[RegisterComponent]
public sealed partial class NCHazardZoneComponent : Component
{
    [DataField]
    public float Radius = 3f;

    [DataField(required: true)]
    public DamageSpecifier Damage = new();

    [DataField]
    public TimeSpan Interval = TimeSpan.FromSeconds(1);

    /// <summary>Share of the damage that still gets through a breath mask: 0 is full protection.</summary>
    [DataField]
    public float MaskedFactor = 0f;

    /// <summary>What a person feels the first time the air gets to them.</summary>
    [DataField]
    public LocId? Warning;

    [ViewVariables]
    public TimeSpan NextTick;

    [ViewVariables]
    public readonly HashSet<EntityUid> Warned = new();
}

/// <summary>
/// A ruin about to come down. Someone walking under it hears it creak; whoever is still under it when the warning
/// runs out is hit by falling debris and knocked down. Rearms after a while, or comes down only once.
/// </summary>
[RegisterComponent]
public sealed partial class NCCollapseHazardComponent : Component
{
    [DataField]
    public float Radius = 2f;

    [DataField]
    public TimeSpan Warning = TimeSpan.FromSeconds(2.5);

    [DataField(required: true)]
    public DamageSpecifier Damage = new();

    [DataField]
    public TimeSpan Knockdown = TimeSpan.FromSeconds(3);

    /// <summary>Time until it can come down again; zero means it falls once.</summary>
    [DataField]
    public TimeSpan Rearm = TimeSpan.Zero;

    /// <summary>Debris left where it fell.</summary>
    [DataField]
    public EntProtoId? Rubble;

    [DataField]
    public SoundSpecifier? CreakSound;

    [DataField]
    public SoundSpecifier? FallSound;

    [ViewVariables]
    public TimeSpan? FallsAt;

    [ViewVariables]
    public TimeSpan ArmedAt;

    [ViewVariables]
    public bool Spent;
}

/// <summary>
/// A hidden sinkhole. Running onto it drops you in: damage and a knockdown. Its step trigger only fires at a
/// run, so walking carefully across ruins is how you get past.
/// </summary>
[RegisterComponent]
public sealed partial class NCPitfallComponent : Component
{
    [DataField(required: true)]
    public DamageSpecifier Damage = new();

    [DataField]
    public TimeSpan Knockdown = TimeSpan.FromSeconds(4);

    [DataField]
    public SoundSpecifier? FallSound;
}

/// <summary>A floor plate wired to the mains: stepping on it shocks you while it is live.</summary>
[RegisterComponent]
public sealed partial class NCShockTrapComponent : Component
{
    [DataField]
    public int ShockDamage = 20;

    [DataField]
    public TimeSpan ShockTime = TimeSpan.FromSeconds(4);
}

/// <summary>An automated blade arm: it lashes out at anyone who comes within reach, then needs a moment.</summary>
[RegisterComponent]
public sealed partial class NCBladeTrapComponent : Component
{
    [DataField]
    public float Reach = 1.3f;

    [DataField(required: true)]
    public DamageSpecifier Damage = new();

    [DataField]
    public TimeSpan Interval = TimeSpan.FromSeconds(1.5);

    [DataField]
    public SoundSpecifier? SwingSound;

    [ViewVariables]
    public TimeSpan NextSwing;
}

/// <summary>
/// A trap that can be made safe: by hand with a multitool, or all at once by hacking the control panel of its
/// network.
/// </summary>
[RegisterComponent]
public sealed partial class NCTrapComponent : Component
{
    /// <summary>Traps and panels with the same network id belong together.</summary>
    [DataField]
    public string? Network;

    [DataField]
    public bool Disarmed;

    [DataField]
    public TimeSpan DisarmTime = TimeSpan.FromSeconds(6);
}

/// <summary>The control panel of a trap network: hacking it turns every trap of the network off.</summary>
[RegisterComponent]
public sealed partial class NCTrapControlComponent : Component
{
    [DataField(required: true)]
    public string Network = string.Empty;

    [DataField]
    public TimeSpan HackTime = TimeSpan.FromSeconds(8);

    [DataField]
    public bool Hacked;
}

/// <summary>
/// A hazard that holds something a laboratory wants. Hold a vial or beaker to it and wait, inside the hazard, to
/// draw a sample. It holds only so much at once and slowly builds up again.
/// </summary>
[RegisterComponent]
public sealed partial class NCHazardSampleComponent : Component
{
    [DataField(required: true)]
    public Robust.Shared.Prototypes.ProtoId<Content.Shared.Chemistry.Reagent.ReagentPrototype> Reagent;

    /// <summary>Units one draw takes.</summary>
    [DataField]
    public float UnitsPerDraw = 5f;

    /// <summary>Units the hazard holds at most, and at the start.</summary>
    [DataField]
    public float Capacity = 15f;

    [DataField]
    public float Stock = 15f;

    /// <summary>Units that build up again every minute.</summary>
    [DataField]
    public float RefillPerMinute = 0.5f;

    [DataField]
    public TimeSpan DrawTime = TimeSpan.FromSeconds(6);

    [ViewVariables]
    public TimeSpan LastRefill;
}

[Serializable, NetSerializable]
public sealed partial class NCHazardSampleDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class NCTrapDisarmDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class NCTrapControlHackDoAfterEvent : SimpleDoAfterEvent;

/// <summary>
/// A rigged charge that brings a building down: once armed it counts down, warning everyone around, then hits
/// everything in the radius with falling floors. It can be armed by hand (or by its owner) and disarmed with a
/// multitool before it goes.
/// </summary>
[RegisterComponent]
public sealed partial class NCSelfDestructComponent : Component
{
    [DataField]
    public TimeSpan Countdown = TimeSpan.FromSeconds(60);

    [DataField]
    public float Radius = 14f;

    [DataField(required: true)]
    public DamageSpecifier Damage = new();

    [DataField]
    public TimeSpan Knockdown = TimeSpan.FromSeconds(4);

    [DataField]
    public EntProtoId? Rubble;

    [DataField]
    public int RubbleCount = 12;

    [DataField]
    public TimeSpan DisarmTime = TimeSpan.FromSeconds(10);

    [DataField]
    public SoundSpecifier? AlarmSound;

    [DataField]
    public SoundSpecifier? BlastSound;

    [ViewVariables]
    public TimeSpan? DetonatesAt;

    [ViewVariables]
    public TimeSpan NextWarning;

    [ViewVariables]
    public bool Spent;
}

[Serializable, NetSerializable]
public sealed partial class NCSelfDestructDisarmDoAfterEvent : SimpleDoAfterEvent;
