// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

namespace Content.Server._NC.Factions;

/// <summary>Who has hurt a faction's NPC, so attacking, downing and killing it cost standing once each.</summary>
[RegisterComponent]
public sealed partial class NCFactionVictimComponent : Component
{
    public readonly HashSet<EntityUid> Attackers = new();
    public EntityUid? LastAttacker;
    public TimeSpan LastHit;
    public bool Downed;
}
