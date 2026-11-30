// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using System.Linq;
using Content.Shared._NC.Fixers;
using Content.Shared._NC.Fixers.Story;
using Content.Shared.Interaction;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._NC.Fixers.Story;

/// <summary>
/// Story meetings as dialogue scenes. When a character opens the window of a fixer their story waits on, the
/// fixer speaks: a plain chapter starts its job right there, a choice or the opening of a story ends on the ways
/// forward this fixer offers. Endings and turns of the story are told the same way.
/// </summary>
public sealed partial class NCStorylineSystem
{
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    /// <summary>How close a crewmate has to stand to watch a story scene with the one it belongs to, in tiles.</summary>
    private const float SceneShareRange = 7f;

    private readonly HashSet<int> _crewScratch = new();

    /// <summary>Scenes already sent this tick, so a crewmate on the same story does not watch one twice.</summary>
    private readonly HashSet<(NetUserId User, string Story, string Line)> _sentScenes = new();
    private GameTick _sentTick;

    private const float MeetingRange = 3f;
    private static readonly LocId TakeChoice = "nc-story-scene-take";

    /// <summary>Stories whose opening a fixer has already pitched to a character this round.</summary>
    private readonly HashSet<(int Profile, string Story)> _pitched = new();

    private void OnFixerOpened(NCFixerOpenedEvent args)
    {
        if (!_reputation.TryGetProfile(args.User, out var profileId) ||
            !_states.TryGetValue(profileId, out var document) ||
            Now() is not { } now ||
            _missions.TryGetCurrentMission(profileId, out _, out _) ||
            !_missions.CanWorkFor(args.Fixer.Comp.Fixer, args.User))
        {
            return;
        }

        var session = CompOrNull<ActorComponent>(args.User)?.PlayerSession;

        var reputation = _reputation.GetReputation(profileId);
        foreach (var story in _prototypes.EnumeratePrototypes<NCStorylinePrototype>().OrderBy(value => value.ID))
        {
            if (!TryGetOpenChapter(story, document, reputation, now, out var chapter, out _))
                continue;

            var allowed = new List<int>();
            for (var index = 0; index < chapter.Options.Count; index++)
            {
                var option = chapter.Options[index];
                if (FlagsAllow(document, option.RequiredFlags, option.ForbiddenFlags))
                    allowed.Add(index);
            }

            var here = allowed
                .Where(index => _prototypes.TryIndex(chapter.Options[index].Mission, out var mission) &&
                                mission.Fixer == args.Fixer.Comp.Fixer)
                .ToList();
            if (here.Count == 0)
                continue;

            var started = document.Stories.ContainsKey(story.ID);
            var fixerEntity = GetNetEntity(args.Fixer.Owner);
            if (started && allowed.Count == 1)
            {
                // A plain chapter: the meeting is the job. It starts as the fixer begins to talk.
                var option = chapter.Options[here[0]];
                if (TryAcceptChapter(args.Fixer, args.User, story.ID, chapter.Id, here[0]))
                {
                    if (session != null)
                    {
                        SendScene(session, story, chapter, args.Fixer.Comp.Fixer, fixerEntity,
                            SceneLines(option), new List<NCStorySceneChoice>());
                    }

                    _missions.UpdateUi(args.Fixer);
                    SyncJournal(profileId);
                }

                return;
            }

            // A choice, or a story not begun: the fixer makes the pitch and the player decides. An opening is
            // pitched once a round so a fixer does not repeat it every time the window opens.
            if (session == null || !started && !_pitched.Add((profileId, story.ID)))
                continue;

            var lines = here.SelectMany(index => SceneLines(chapter.Options[index])).ToList();
            var choices = here
                .Select(index => new NCStorySceneChoice(story.ID, chapter.Id, index, chapter.Options[index].Choice ?? TakeChoice))
                .ToList();
            SendScene(session, story, chapter, args.Fixer.Comp.Fixer, fixerEntity, lines, choices);
            return;
        }
    }

    private void OnSceneChoice(NCStorySceneChoiceEvent args, EntitySessionEventArgs session)
    {
        if (session.SenderSession.AttachedEntity is not { } user ||
            !_prototypes.TryIndex(args.Story, out var story) ||
            story.GetChapter(args.Chapter) is not { } chapter ||
            args.Option < 0 || args.Option >= chapter.Options.Count ||
            !_prototypes.TryIndex(chapter.Options[args.Option].Mission, out var mission) ||
            _missions.FindFixer(mission.Fixer) is not { } fixer ||
            !_interaction.InRangeUnobstructed(user, fixer.Owner, MeetingRange))
        {
            return;
        }

        if (!TryAcceptChapter(fixer, user, story.ID, chapter.Id, args.Option))
            return;

        _missions.UpdateUi(fixer);
        if (_reputation.TryGetProfile(user, out var profileId))
            SyncJournal(profileId);
    }

    /// <summary>The lines of an option's scene; without a written scene the job's own briefing is the line.</summary>
    private List<NCSceneLine> SceneLines(NCStoryOption option)
    {
        if (option.Scene.Count > 0)
            return option.Scene;

        if (_prototypes.TryIndex(option.Mission, out var mission) && mission.Description is { } description)
            return new List<NCSceneLine> { new() { Text = description } };

        return new List<NCSceneLine>();
    }

    private void SendScene(
        ICommonSession session,
        NCStorylinePrototype story,
        NCStoryChapter? chapter,
        ProtoId<NCFixerPrototype>? fixer,
        NetEntity? fixerEntity,
        List<NCSceneLine> lines,
        List<NCStorySceneChoice> choices)
    {
        if (lines.Count == 0 && choices.Count == 0)
            return;

        if (MarkSent(session, story, lines))
            RaiseNetworkEvent(new NCStorySceneEvent(story.ID, chapter?.Title, fixer, fixerEntity, lines, choices), session);
        ShareScene(session, story, chapter, fixer, fixerEntity, lines);
    }

    /// <summary>
    /// The crew standing with the one whose story it is watches the scene too, without its choices: the one
    /// whose chapter it is decides.
    /// </summary>
    private void ShareScene(
        ICommonSession owner,
        NCStorylinePrototype story,
        NCStoryChapter? chapter,
        ProtoId<NCFixerPrototype>? fixer,
        NetEntity? fixerEntity,
        List<NCSceneLine> lines)
    {
        if (lines.Count == 0 || owner.AttachedEntity is not { } body || !_reputation.TryGetProfile(body, out var profileId))
            return;

        _missions.GetCrewmates(profileId, _crewScratch);
        if (_crewScratch.Count == 0)
            return;

        var coordinates = Transform(body).Coordinates;
        foreach (var session in _players.Sessions)
        {
            if (session == owner || session.AttachedEntity is not { } other ||
                !_reputation.TryGetProfile(other, out var otherProfile) || !_crewScratch.Contains(otherProfile) ||
                !_transform.InRange(Transform(other).Coordinates, coordinates, SceneShareRange) ||
                !MarkSent(session, story, lines))
            {
                continue;
            }

            RaiseNetworkEvent(new NCStorySceneEvent(story.ID, chapter?.Title, fixer, fixerEntity, lines,
                new List<NCStorySceneChoice>(), GetNetEntity(body)), session);
        }
    }

    /// <summary>Records a scene as sent to a player this tick; false when it already was.</summary>
    private bool MarkSent(ICommonSession session, NCStorylinePrototype story, List<NCSceneLine> lines)
    {
        if (_sentTick != _timing.CurTick)
        {
            _sentTick = _timing.CurTick;
            _sentScenes.Clear();
        }

        var line = lines.Count > 0 ? lines[0].Text.Id : string.Empty;
        return _sentScenes.Add((session.UserId, story.ID, line));
    }

    /// <summary>A line told by the narrator: an ending, a failure, a turn of the story.</summary>
    private void Narrate(int profileId, NCStorylinePrototype story, LocId text)
    {
        foreach (var session in _players.Sessions)
        {
            if (session.AttachedEntity is { } entity &&
                _reputation.TryGetProfile(entity, out var sessionProfile) &&
                sessionProfile == profileId)
            {
                SendScene(session, story, null, null, null,
                    new List<NCSceneLine> { new() { Speaker = NCSceneSpeaker.Narrator, Text = text } },
                    new List<NCStorySceneChoice>());
                return;
            }
        }
    }
}
