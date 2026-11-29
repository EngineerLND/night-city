// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Content.Shared._NC.Medical.Cyberware.Abilities;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared._NC.Combat.Bosses;

/// <summary>
/// A named enemy that fights with more than its gun: real cyberware it switches on as the fight needs it, and
/// scripted abilities with cooldowns and phase triggers. The boss picks the nearest player it can see as its
/// target and turns on whoever hurts it; phases go by how much trauma it has taken out of its endurance.
/// </summary>
[RegisterComponent]
public sealed partial class NCBossComponent : Component
{
    /// <summary>How far the boss notices players it can see.</summary>
    [DataField]
    public float AggroRange = 10f;

    /// <summary>Trauma the boss takes before it counts as worn down; phase thresholds are shares of it.</summary>
    [DataField]
    public float Endurance = 300f;

    /// <summary>Cyberware fitted into the boss when it appears, with everything it depends on.</summary>
    [DataField]
    public List<EntProtoId> Implants = new();

    [DataField]
    public List<NCBossAbility> Abilities = new();

    [ViewVariables]
    public EntityUid? Target;

    [ViewVariables]
    public bool Engaged;

    [ViewVariables]
    public bool ImplantsFitted;

    [ViewVariables]
    public float DamageTaken;

    [ViewVariables]
    public TimeSpan NextThink;

    [ViewVariables]
    public readonly Dictionary<int, TimeSpan> Ready = new();

    /// <summary>Phase triggers already spent, by ability index and threshold index.</summary>
    [ViewVariables]
    public readonly HashSet<(int Ability, int Threshold)> Spent = new();

    [ViewVariables]
    public EntityUid? PounceVictim;

    [ViewVariables]
    public TimeSpan PounceLandsAt;
}

public enum NCBossAbilityKind : byte
{
    /// <summary>Keep a fitted cyberware module switched on while the target is within range.</summary>
    Cyberware,

    /// <summary>Fire a spread of projectiles at the target.</summary>
    Burst,

    /// <summary>At each threshold, release entities (a nanite swarm, smoke) around itself.</summary>
    Swarm,

    /// <summary>When the fight starts, switch off the lights around.</summary>
    LightsOut,

    /// <summary>Fade from sight while nobody is within range; show up to strike.</summary>
    Stealth,

    /// <summary>Leap at the target and knock it down on landing.</summary>
    Pounce,

    /// <summary>At each threshold, call others to the fight.</summary>
    Summon,

    /// <summary>Say a line when the fight starts or at each threshold.</summary>
    Bark,

    /// <summary>
    /// Wait hidden until someone comes within range (or hurts the boss), then strike first.
    /// </summary>
    Ambush,

    /// <summary>At each threshold, arm the nearest self-destruct charge within the radius.</summary>
    Detonate,
}

[DataDefinition]
public sealed partial class NCBossAbility
{
    [DataField(required: true)]
    public NCBossAbilityKind Kind;

    /// <summary>The target has to be within this distance.</summary>
    [DataField]
    public float Range = 6f;

    /// <summary>The target has to be at least this far.</summary>
    [DataField]
    public float MinRange;

    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromSeconds(8);

    /// <summary>Cyberware: the ability profile of the module to switch.</summary>
    [DataField]
    public ProtoId<NCCyberwareAbilityPrototype>? Module;

    /// <summary>Burst projectile, swarm cloud or summoned mob.</summary>
    [DataField]
    public EntProtoId? Spawn;

    [DataField]
    public int Count = 1;

    /// <summary>Burst: total spread angle in degrees.</summary>
    [DataField]
    public float Spread;

    /// <summary>Burst projectile or pounce speed.</summary>
    [DataField]
    public float Speed = 20f;

    /// <summary>Shares of endurance left (1 is untouched) below which the ability fires once each.</summary>
    [DataField]
    public List<float> Thresholds = new();

    /// <summary>Swarm, summon and lights-out radius.</summary>
    [DataField]
    public float Radius = 8f;

    /// <summary>Pounce: how long the target stays down.</summary>
    [DataField]
    public TimeSpan Knockdown = TimeSpan.FromSeconds(2);

    /// <summary>Bark line, or the line said when the ability fires.</summary>
    [DataField]
    public LocId? Line;

    [DataField]
    public SoundSpecifier? Sound;
}
