// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using Content.Server._NC.Combat.Damage;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Content.Shared.NPC.Components;

namespace Content.Server._NC.Factions;

/// <summary>What a faction remembers: hurting, downing or killing its people, stealing from it and jobs against it.</summary>
public sealed partial class NCFactionStandingSystem
{
    public const int AttackPenalty = 3;
    public const int DownPenalty = 10;
    public const int KillPenalty = 20;
    public const int TheftPenalty = 8;
    public const int JobPenalty = 8;

    /// <summary>How long a hit still counts when the victim goes down.</summary>
    private static readonly TimeSpan CreditWindow = TimeSpan.FromSeconds(60);

    private void InitializeActs()
    {
        SubscribeLocalEvent<NpcFactionMemberComponent, NCCombatImpactConfirmedEvent>(OnMemberHit);
        SubscribeLocalEvent<NpcFactionMemberComponent, MobStateChangedEvent>(OnMemberStateChanged);
    }

    private void OnMemberHit(Entity<NpcFactionMemberComponent> ent, ref NCCombatImpactConfirmedEvent args)
    {
        var origin = args.Instigator;
        if (origin == ent.Owner || !IsCharacter(origin) || !TryGetFaction(ent, out var faction))
        {
            return;
        }

        var victim = EnsureComp<NCFactionVictimComponent>(ent);
        victim.LastAttacker = origin;
        victim.LastHit = _timing.CurTime;
        if (victim.Attackers.Add(origin))
            ChangeStanding(origin, faction.ID, -AttackPenalty);
    }

    private void OnMemberStateChanged(Entity<NpcFactionMemberComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState is not (MobState.Critical or MobState.Dead) ||
            !TryComp<NCFactionVictimComponent>(ent, out var victim) ||
            victim.LastAttacker is not { } attacker || TerminatingOrDeleted(attacker) ||
            _timing.CurTime - victim.LastHit > CreditWindow ||
            !TryGetFaction(ent, out var faction))
        {
            return;
        }

        var penalty = args.NewMobState == MobState.Dead
            ? KillPenalty - (victim.Downed ? DownPenalty : 0)
            : victim.Downed ? 0 : DownPenalty;
        victim.Downed = true;
        ChangeStanding(attacker, faction.ID, -penalty);
    }

    /// <summary>Someone was caught taking a faction's goods in front of its guard.</summary>
    public void RecordTheft(EntityUid thief, EntityUid guard)
    {
        if (TryGetFaction(guard, out var faction))
            ChangeStanding(thief, faction.ID, -TheftPenalty);
    }

    /// <summary>A crew finished a job against the faction that holds the objective.</summary>
    public void RecordJob(IEnumerable<int> profiles, string owner)
    {
        if (!TryGetOwnerFaction(owner, out var faction))
            return;

        foreach (var profile in profiles)
            ChangeProfileStanding(profile, faction.ID, -JobPenalty);
    }

    /// <summary>Only people with a mind earn standings; NPCs settle their scores through NPC factions.</summary>
    private bool IsCharacter(EntityUid uid)
    {
        return TryComp<MindContainerComponent>(uid, out var mind) && mind.HasMind;
    }
}
