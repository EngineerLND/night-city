// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Robust.Shared.GameStates;

namespace Content.Shared._NC.Medical.Pharmacology;

/// <summary>
/// What the active compounds do to a body in a fight: how fast it moves, how hard and how often it strikes, how
/// steady it aims, how it shrugs off a hit. The server derives it from the compounds; it is networked so movement and
/// guns predict with it. One means unchanged everywhere except the resistances, where zero means none.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class NCDrugEnhancementComponent : Component
{
    [DataField, AutoNetworkedField]
    public float MovementSpeed = 1f;

    [DataField, AutoNetworkedField]
    public float MeleeDamage = 1f;

    [DataField, AutoNetworkedField]
    public float MeleeAttackRate = 1f;

    /// <summary>Gun spread multiplier; below one aims tighter.</summary>
    [DataField, AutoNetworkedField]
    public float GunSpread = 1f;

    [DataField, AutoNetworkedField]
    public float FireRate = 1f;

    /// <summary>Share of a hit's trauma that does not count towards a flinch, 0 to 1.</summary>
    [DataField, AutoNetworkedField]
    public float StaggerResistance;

    /// <summary>Multiplier on the trauma of a hit that got past the armor; below one the body takes less.</summary>
    [DataField, AutoNetworkedField]
    public float IncomingTrauma = 1f;
}

/// <summary>Raised on an attacker to scale the damage of its melee attacks.</summary>
[ByRefEvent]
public record struct NCGetUserMeleeDamageMultiplierEvent(float Multiplier = 1f);

/// <summary>Raised on an attacker to scale how often it can strike in melee.</summary>
[ByRefEvent]
public record struct NCGetUserMeleeAttackRateMultiplierEvent(float Multiplier = 1f);
