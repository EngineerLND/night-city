// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using System.Linq;
using Content.Shared._NC.Fixers;
using Content.Shared.Actions;
using Content.Shared.Mind;

namespace Content.Server._NC.Fixers;

/// <summary>Keeps the job window and its action button of everyone working a job in step with it.</summary>
public sealed partial class NCFixerMissionSystem
{
    [Dependency] private SharedActionsSystem _actions = default!;

    /// <summary>Keeps the job window on the body of the leader and of every crew member.</summary>
    private void SyncMissionInfo(ActiveMission active)
    {
        var minds = Minds(active).ToHashSet();
        foreach (var (mind, previous) in active.InfoBodies.ToList())
        {
            var current = CompOrNull<MindComponent>(mind)?.OwnedEntity;
            if (minds.Contains(mind) && current == previous)
                continue;

            RemoveMissionInfo(previous);
            active.InfoBodies.Remove(mind);
        }

        foreach (var mind in minds)
        {
            if (CompOrNull<MindComponent>(mind)?.OwnedEntity is not { } body || TerminatingOrDeleted(body))
                continue;

            active.InfoBodies[mind] = body;
            SyncMissionInfo(active, body);
        }
    }

    private void SyncMissionInfo(ActiveMission active, EntityUid body)
    {
        var info = EnsureComp<NCActiveMissionComponent>(body);
        var objective = Describe(active.Objective);
        var drop = Describe(active.Drop);
        if (info.Mission != active.Mission || info.Fixer != active.Fixer || info.Status != active.Status ||
            info.Deadline != active.Deadline || info.Objective != objective || info.Drop != drop ||
            info.TargetName != active.TargetName)
        {
            info.Mission = active.Mission;
            info.Fixer = active.Fixer;
            info.Status = active.Status;
            info.Deadline = active.Deadline;
            info.Objective = objective;
            info.Drop = drop;
            info.TargetName = active.TargetName;
            Dirty(body, info);
        }

        if (info.ActionEntity == null || !Exists(info.ActionEntity.Value))
        {
            _actions.AddAction(body, ref info.ActionEntity, info.Action);
            Dirty(body, info);
        }
    }

    private void ClearMissionInfo(ActiveMission active)
    {
        foreach (var body in active.InfoBodies.Values)
        {
            RemoveMissionInfo(body);
        }

        active.InfoBodies.Clear();
    }

    private void RemoveMissionInfo(EntityUid body)
    {
        if (TerminatingOrDeleted(body) || !TryComp<NCActiveMissionComponent>(body, out var info))
            return;

        if (info.ActionEntity is { } action)
            _actions.RemoveAction(action);
        RemComp(body, info);
    }
}
