// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using System.Linq;
using Content.Shared._NC.Fixers;
using Content.Shared._NC.Fixers.Story;
using Content.Shared._NC.Persistence.Time;
using Content.Shared.Actions;
using Robust.Shared.Player;

namespace Content.Server._NC.Fixers.Story;

/// <summary>
/// The story journal on the character's body: what to do now in every story under way. It names the current
/// chapter and the ways forward from it, where their fixers stand and how long a wait has left, and nothing
/// further on. Kept in step with the story and the job every couple of seconds.
/// </summary>
public sealed partial class NCStorylineSystem
{
    [Dependency] private SharedActionsSystem _actions = default!;

    private static readonly TimeSpan JournalInterval = TimeSpan.FromSeconds(2);
    private TimeSpan _nextJournal;

    private void UpdateJournals()
    {
        if (_timing.CurTime < _nextJournal)
            return;

        _nextJournal = _timing.CurTime + JournalInterval;
        foreach (var session in _players.Sessions)
        {
            if (session.AttachedEntity is not { } body || !_reputation.TryGetProfile(body, out var profileId))
                continue;

            var entries = BuildJournal(profileId, body);
            SetJournal(body, entries);
            foreach (var entry in entries)
            {
                if (entry.Step == NCStoryStep.Call && !entry.Busy)
                    TryAnswerCall(session, body, profileId, entry);
            }
        }
    }

    /// <summary>Refreshes the journals of a story's team now, after the story moved.</summary>
    private void SyncTeam(StoryRun run)
    {
        foreach (var (_, body, profile) in TeamInGame(run).ToList())
            SetJournal(body, BuildJournal(profile, body));
    }

    /// <summary>Refreshes the journal of a character now.</summary>
    private void SyncJournal(int profileId)
    {
        foreach (var session in _players.Sessions)
        {
            if (session.AttachedEntity is { } body &&
                _reputation.TryGetProfile(body, out var sessionProfile) &&
                sessionProfile == profileId)
            {
                SetJournal(body, BuildJournal(profileId, body));
                return;
            }
        }
    }

    /// <summary>
    /// What the character's job window shows for its stories now. With the body, a chapter whose fixers all
    /// keep their jobs for an employer the character does not work for this round shows as off duty.
    /// </summary>
    public List<NCStoryJournalEntry> BuildJournal(int profileId, EntityUid? body = null)
    {
        var entries = new List<NCStoryJournalEntry>();
        if (Now() is not { } now)
            return entries;

        var hasJob = _missions.TryGetCurrentMission(profileId, out var current, out _);
        foreach (var (storyId, progress) in _runs.OrderBy(pair => pair.Key))
        {
            if (progress.Status != StoryStatus.Active || !progress.Team.Contains(profileId) ||
                !_prototypes.TryIndex<NCStorylinePrototype>(storyId, out var story) ||
                story.GetChapter(progress.Chapter) is not { } chapter)
            {
                continue;
            }

            var options = chapter.Options
                .Where(option => FlagsAllow(progress.Flags, option.RequiredFlags, option.ForbiddenFlags))
                .ToList();
            // Someone in the team may be on the chapter's job without this character.
            var working = progress.Working || hasJob && chapter.Options.Any(option => option.Mission == current);

            NCStoryStep step;
            TimeSpan? readyAt = null;
            if (working)
            {
                step = NCStoryStep.Working;
            }
            else if (now.Ticks < progress.AvailableAt)
            {
                step = NCStoryStep.Waiting;
                readyAt = _timing.CurTime + TimeSpan.FromTicks(progress.AvailableAt - now.Ticks);
            }
            else if (chapter.Start == NCStoryStart.Call && options.Count == 1)
            {
                step = NCStoryStep.Call;
            }
            else
            {
                step = options.Count > 1 ? NCStoryStep.Choice : NCStoryStep.Meeting;
            }

            if (step is NCStoryStep.Meeting or NCStoryStep.Choice or NCStoryStep.Call && body is { } user &&
                options.Count > 0 &&
                !options.Any(option => _prototypes.TryIndex(option.Mission, out var offered) &&
                                       _missions.CanWorkFor(offered.Fixer, user)))
            {
                step = NCStoryStep.OffDuty;
            }

            var ways = new List<NCStoryJournalOption>();
            if (step is NCStoryStep.Meeting or NCStoryStep.Choice or NCStoryStep.OffDuty)
            {
                foreach (var option in options)
                {
                    if (!_prototypes.TryIndex(option.Mission, out var mission))
                        continue;

                    ways.Add(new NCStoryJournalOption(mission.Fixer, option.Choice, _missions.DescribeFixer(mission.Fixer)));
                }
            }

            entries.Add(new NCStoryJournalEntry(story.ID, chapter.Id, progress.Number, step, readyAt, hasJob && !working, ways));
        }

        return entries;
    }

    private void SetJournal(EntityUid body, List<NCStoryJournalEntry> entries)
    {
        if (entries.Count == 0)
        {
            if (TryComp<NCStoryJournalComponent>(body, out var old))
            {
                if (old.ActionEntity is { } oldAction)
                    _actions.RemoveAction(oldAction);
                RemComp(body, old);
            }

            return;
        }

        var journal = EnsureComp<NCStoryJournalComponent>(body);
        var changed = journal.Entries.Count != entries.Count;
        for (var i = 0; !changed && i < entries.Count; i++)
        {
            changed = !journal.Entries[i].SameAs(entries[i]);
        }

        if (changed)
        {
            journal.Entries = entries;
            Dirty(body, journal);
        }

        // One job window button: the job's own while a job runs, the journal's otherwise.
        if (HasComp<NCActiveMissionComponent>(body))
        {
            if (journal.ActionEntity is { } action)
            {
                _actions.RemoveAction(action);
                journal.ActionEntity = null;
                Dirty(body, journal);
            }
        }
        else if (journal.ActionEntity == null || !Exists(journal.ActionEntity.Value))
        {
            _actions.AddAction(body, ref journal.ActionEntity, journal.Action);
            Dirty(body, journal);
        }
    }

    /// <summary>A chapter that starts with a call: the fixer gives the job wherever the character is.</summary>
    private void TryAnswerCall(ICommonSession session, EntityUid body, int profileId, NCStoryJournalEntry entry)
    {
        if (!_runs.TryGetValue(entry.Story, out var run) ||
            !_prototypes.TryIndex(entry.Story, out var story) ||
            story.GetChapter(entry.Chapter) is not { } chapter)
        {
            return;
        }

        for (var index = 0; index < chapter.Options.Count; index++)
        {
            var option = chapter.Options[index];
            if (!FlagsAllow(run.Flags, option.RequiredFlags, option.ForbiddenFlags) ||
                !_prototypes.TryIndex(option.Mission, out var mission) ||
                _missions.FindFixer(mission.Fixer) is not { } fixer)
            {
                continue;
            }

            if (TryAcceptChapter(fixer, body, story.ID, chapter.Id, index))
                SendScene(session, story, chapter, mission.Fixer, null, SceneLines(option), new List<NCStorySceneChoice>());
            return;
        }
    }
}
