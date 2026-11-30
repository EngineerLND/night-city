// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Content.Server._NC.LivingCity.Time;
using Content.Server.Chat.Managers;
using Content.Server.Database;
using Content.Server.Preferences.Managers;
using Content.Shared._NC.Fixers;
using Content.Shared._NC.Fixers.Story;
using Content.Shared._NC.Persistence.Time;
using Content.Shared.GameTicking;
using Robust.Server.Player;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._NC.Fixers.Story;

/// <summary>
/// Walks characters through <see cref="NCStorylinePrototype"/> stories. Each chapter is an ordinary fixer mission
/// taken from the story block of a fixer window; its outcome moves the story to the next chapter, a branch, a
/// retry or an ending. Progress and story flags are stored per character and saved after every change, so a
/// story goes on in the next round. Waits between chapters count active world time only.
/// </summary>
public sealed partial class NCStorylineSystem : EntitySystem
{
    private const int DocumentVersion = 1;
    private static readonly TimeSpan ReadyCheckInterval = TimeSpan.FromSeconds(10);

    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IServerPreferencesManager _preferences = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private NCFixerMissionSystem _missions = default!;
    [Dependency] private NCStreetReputationSystem _reputation = default!;
    [Dependency] private NCActiveWorldTimeSystem _worldTime = default!;

    private readonly Dictionary<int, StoryDocument> _states = new();
    private readonly Dictionary<int, Task> _saves = new();
    private TimeSpan _nextReadyCheck;
    private bool _validated;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawnComplete);
        SubscribeLocalEvent<NCFixerCollectStoryOffersEvent>(OnCollectOffers);
        SubscribeLocalEvent<NCFixerComponent, NCFixerAcceptStoryMessage>(OnAcceptStory);
        SubscribeLocalEvent<NCFixerMissionEvent>(OnMissionEvent);
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);
        SubscribeLocalEvent<NCFixerOpenedEvent>(OnFixerOpened);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
        SubscribeNetworkEvent<NCStorySceneChoiceEvent>(OnSceneChoice);
    }

    private void OnRoundRestart(RoundRestartCleanupEvent args)
    {
        _pitched.Clear();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        if (!_validated)
        {
            _validated = true;
            Validate();
        }

        UpdateJournals();
        if (_timing.CurTime < _nextReadyCheck)
            return;

        _nextReadyCheck = _timing.CurTime + ReadyCheckInterval;
        AnnounceReadyChapters();
    }

    #region Loading

    private async void OnPlayerSpawnComplete(PlayerSpawnCompleteEvent args)
    {
        if (!_preferences.TryGetSelectedNCCharacterId(args.Player.UserId, out var characterId) || !characterId.IsValid)
            return;

        var profileId = characterId.Value;
        if (_states.ContainsKey(profileId))
            return;

        try
        {
            var payload = await _db.GetNCStoryStateAsync(profileId);
            if (TryParse(payload, out var document))
            {
                _states.TryAdd(profileId, document);
                SyncJournal(profileId);
            }
            else
                Log.Error($"Story state of profile {profileId} is unreadable; its stories stay closed this round.");
        }
        catch (Exception exception)
        {
            // Without the stored state nothing is offered, so a failed read never overwrites real progress.
            Log.Error($"Unable to load the story state of profile {profileId}: {exception}");
        }
    }

    private static bool TryParse(string? payload, out StoryDocument document)
    {
        document = new StoryDocument();
        if (string.IsNullOrEmpty(payload))
            return true;

        try
        {
            if (JsonSerializer.Deserialize<StoryDocument>(payload) is not { Version: DocumentVersion } parsed)
                return false;

            document = parsed;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private void Save(int profileId, StoryDocument document)
    {
        var payload = JsonSerializer.Serialize(document);
        var previous = _saves.GetValueOrDefault(profileId) ?? Task.CompletedTask;
        _saves[profileId] = SaveAfter(previous, profileId, payload);
    }

    /// <summary>Writes one character's saves in order, so a slow write never lands after a newer one.</summary>
    private async Task SaveAfter(Task previous, int profileId, string payload)
    {
        try
        {
            await previous;
        }
        catch
        {
            // The earlier write already logged its failure; this one carries the newer state anyway.
        }

        try
        {
            await _db.SetNCStoryStateAsync(profileId, payload);
        }
        catch (Exception exception)
        {
            Log.Error($"Unable to save the story state of profile {profileId}: {exception}");
        }
    }

    #endregion

    #region Offers

    private void OnCollectOffers(NCFixerCollectStoryOffersEvent args)
    {
        if (!_reputation.TryGetProfile(args.User, out var profileId) ||
            !_states.TryGetValue(profileId, out var document) ||
            Now() is not { } now)
        {
            return;
        }

        // A corporate or precinct contact keeps its stories for its own people.
        if (!_missions.CanWorkFor(args.Fixer, args.User))
            return;

        var reputation = _reputation.GetReputation(profileId);
        foreach (var story in _prototypes.EnumeratePrototypes<NCStorylinePrototype>().OrderBy(value => value.ID))
        {
            if (!TryGetOpenChapter(story, document, reputation, now, out var chapter, out var number))
                continue;

            for (var index = 0; index < chapter.Options.Count; index++)
            {
                var option = chapter.Options[index];
                if (_prototypes.TryIndex(option.Mission, out var mission) &&
                    mission.Fixer == args.Fixer &&
                    FlagsAllow(document, option.RequiredFlags, option.ForbiddenFlags))
                {
                    args.Offers.Add(new NCFixerStoryOffer(story.ID, chapter.Id, index, number));
                }
            }
        }
    }

    /// <summary>The chapter the character can take now: its current one once its wait is over, or the first.</summary>
    private static bool TryGetOpenChapter(
        NCStorylinePrototype story,
        StoryDocument document,
        int reputation,
        NCActiveWorldTime now,
        out NCStoryChapter chapter,
        out int number)
    {
        chapter = default!;
        number = 1;
        if (document.Stories.TryGetValue(story.ID, out var progress))
        {
            if (progress.Status != StoryStatus.Active || now.Ticks < progress.AvailableAt ||
                story.GetChapter(progress.Chapter) is not { } current)
            {
                return false;
            }

            chapter = current;
            number = progress.Number;
            return true;
        }

        if (story.Chapters.Count == 0 || reputation < story.MinimumReputation ||
            !FlagsAllow(document, story.RequiredFlags, story.ForbiddenFlags))
        {
            return false;
        }

        chapter = story.Chapters[0];
        return true;
    }

    private void OnAcceptStory(Entity<NCFixerComponent> ent, ref NCFixerAcceptStoryMessage args)
    {
        TryAcceptChapter(ent, args.Actor, args.Storyline, args.Chapter, args.Option);
        _missions.UpdateUi(ent);
    }

    /// <summary>Gives the user the job of one option of the story chapter this fixer can give it now.</summary>
    public bool TryAcceptChapter(
        Entity<NCFixerComponent> fixer,
        EntityUid user,
        ProtoId<NCStorylinePrototype> storyId,
        string chapterId,
        int optionIndex)
    {
        if (!_reputation.TryGetProfile(user, out var profileId) ||
            !_states.TryGetValue(profileId, out var document) ||
            Now() is not { } now ||
            !_prototypes.TryIndex(storyId, out var story) ||
            !TryGetOpenChapter(story, document, _reputation.GetReputation(profileId), now, out var chapter, out _) ||
            chapter.Id != chapterId ||
            optionIndex < 0 || optionIndex >= chapter.Options.Count)
        {
            return false;
        }

        var option = chapter.Options[optionIndex];
        if (!FlagsAllow(document, option.RequiredFlags, option.ForbiddenFlags) ||
            !_missions.TryAcceptMission(fixer, option.Mission, user))
        {
            return false;
        }

        if (!document.Stories.ContainsKey(story.ID))
        {
            document.Stories[story.ID] = new StoryProgress { Chapter = chapter.Id, AvailableAt = now.Ticks };
            Save(profileId, document);
        }

        SyncJournal(profileId);
        return true;
    }

    #endregion

    #region Outcomes

    private void OnMissionEvent(NCFixerMissionEvent args)
    {
        if (args.Outcome == NCFixerMissionOutcome.Taken ||
            !_states.TryGetValue(args.ProfileId, out var document) ||
            Now() is not { } now)
        {
            return;
        }

        foreach (var (storyId, progress) in document.Stories)
        {
            if (progress.Status != StoryStatus.Active ||
                !_prototypes.TryIndex<NCStorylinePrototype>(storyId, out var story) ||
                story.GetChapter(progress.Chapter) is not { } chapter ||
                chapter.Options.FirstOrDefault(option => option.Mission == args.Mission) is not { } taken)
            {
                continue;
            }

            if (args.Outcome == NCFixerMissionOutcome.Completed)
                Advance(args.ProfileId, document, story, progress, taken, now);
            else
                Fail(args.ProfileId, document, story, progress, taken, now);

            Save(args.ProfileId, document);
            SyncJournal(args.ProfileId);
            return;
        }

        // A crew member who helped with the opening job of a story it could start begins that story too.
        if (args.Outcome != NCFixerMissionOutcome.Completed || args.Leader)
            return;

        var reputation = _reputation.GetReputation(args.ProfileId);
        foreach (var story in _prototypes.EnumeratePrototypes<NCStorylinePrototype>().OrderBy(value => value.ID))
        {
            if (document.Stories.ContainsKey(story.ID) ||
                !TryGetOpenChapter(story, document, reputation, now, out var first, out _) ||
                first.Options.FirstOrDefault(option => option.Mission == args.Mission &&
                    FlagsAllow(document, option.RequiredFlags, option.ForbiddenFlags)) is not { } option)
            {
                continue;
            }

            var progress = new StoryProgress { Chapter = first.Id, AvailableAt = now.Ticks };
            document.Stories[story.ID] = progress;
            Advance(args.ProfileId, document, story, progress, option, now);
            Save(args.ProfileId, document);
            return;
        }
    }

    private void Advance(
        int profileId,
        StoryDocument document,
        NCStorylinePrototype story,
        StoryProgress progress,
        NCStoryOption option,
        NCActiveWorldTime now)
    {
        document.Flags.UnionWith(option.SetFlags);
        var name = Loc.GetString(story.Name);
        if (option.Next is { } nextId && story.GetChapter(nextId) is { } next)
        {
            MoveTo(progress, next, now);
            Message(profileId, next.Delay > TimeSpan.Zero
                ? Loc.GetString("nc-story-chapter-done-wait", ("story", name))
                : Loc.GetString("nc-story-chapter-done", ("story", name), ("fixers", FixerNames(next))));
            return;
        }

        progress.Status = StoryStatus.Completed;
        Message(profileId, option.Ending is { } ending
            ? Loc.GetString(ending)
            : Loc.GetString("nc-story-completed", ("story", name)));
        if (option.Ending is { } endingScene)
            Narrate(profileId, story, endingScene);
    }

    private void Fail(
        int profileId,
        StoryDocument document,
        NCStorylinePrototype story,
        StoryProgress progress,
        NCStoryOption option,
        NCActiveWorldTime now)
    {
        document.Flags.UnionWith(option.FailFlags);
        var name = Loc.GetString(story.Name);
        switch (option.OnFail)
        {
            case NCStoryFailure.Branch when option.FailNext is { } failId && story.GetChapter(failId) is { } branch:
                MoveTo(progress, branch, now);
                Message(profileId, option.FailText is { } branchText
                    ? Loc.GetString(branchText)
                    : Loc.GetString("nc-story-chapter-failed-branch", ("story", name)));
                if (option.FailText is { } branchScene)
                    Narrate(profileId, story, branchScene);
                break;
            case NCStoryFailure.End:
                progress.Status = StoryStatus.Ended;
                Message(profileId, option.FailText is { } endText
                    ? Loc.GetString(endText)
                    : Loc.GetString("nc-story-ended", ("story", name)));
                if (option.FailText is { } endScene)
                    Narrate(profileId, story, endScene);
                break;
            default:
                progress.AvailableAt = now.Advance(option.RetryDelay).Ticks;
                progress.Pending = option.RetryDelay > TimeSpan.Zero;
                Message(profileId, Loc.GetString("nc-story-chapter-retry", ("story", name)));
                break;
        }
    }

    private static void MoveTo(StoryProgress progress, NCStoryChapter chapter, NCActiveWorldTime now)
    {
        progress.Chapter = chapter.Id;
        progress.Number++;
        progress.AvailableAt = now.Advance(chapter.Delay).Ticks;
        progress.Pending = chapter.Delay > TimeSpan.Zero;
    }

    /// <summary>Tells players whose chapter wait just ended which fixer is waiting for them.</summary>
    private void AnnounceReadyChapters()
    {
        if (Now() is not { } now)
            return;

        foreach (var session in _players.Sessions)
        {
            if (session.AttachedEntity is not { } entity ||
                !_reputation.TryGetProfile(entity, out var profileId) ||
                !_states.TryGetValue(profileId, out var document))
            {
                continue;
            }

            var changed = false;
            foreach (var (storyId, progress) in document.Stories)
            {
                if (!progress.Pending || progress.Status != StoryStatus.Active || now.Ticks < progress.AvailableAt ||
                    !_prototypes.TryIndex<NCStorylinePrototype>(storyId, out var story) ||
                    story.GetChapter(progress.Chapter) is not { } chapter)
                {
                    continue;
                }

                progress.Pending = false;
                changed = true;
                _chat.DispatchServerMessage(session, Loc.GetString("nc-story-chapter-ready",
                    ("story", Loc.GetString(story.Name)),
                    ("fixers", FixerNames(chapter))));
            }

            if (changed)
                Save(profileId, document);
        }
    }

    #endregion

    #region Admin

    /// <summary>A readable summary of a loaded character's stories and flags, or null when none is loaded.</summary>
    public IReadOnlyList<string>? Describe(int profileId)
    {
        if (!_states.TryGetValue(profileId, out var document))
            return null;

        var lines = document.Stories
            .OrderBy(value => value.Key)
            .Select(value => $"{value.Key}: {value.Value.Status} {value.Value.Chapter} #{value.Value.Number} (available at {TimeSpan.FromTicks(value.Value.AvailableAt)})")
            .ToList();
        lines.Add($"flags: {string.Join(", ", document.Flags.Order())}");
        return lines;
    }

    /// <summary>
    /// Starts tracking a character with no stored stories, as a first load of an empty state would. For tests and
    /// tools only: on a character whose real state is not loaded yet it would hide that state for the round.
    /// </summary>
    public void LoadEmptyState(int profileId)
    {
        _states.TryAdd(profileId, new StoryDocument());
    }

    /// <summary>Puts a loaded character on a chapter of a story, open right away.</summary>
    public bool TrySetChapter(int profileId, ProtoId<NCStorylinePrototype> storyId, string chapterId)
    {
        if (!_states.TryGetValue(profileId, out var document) ||
            !_prototypes.TryIndex(storyId, out var story) ||
            story.GetChapter(chapterId) == null ||
            Now() is not { } now)
        {
            return false;
        }

        var number = document.Stories.TryGetValue(story.ID, out var old) ? old.Number : 1;
        document.Stories[story.ID] = new StoryProgress { Chapter = chapterId, AvailableAt = now.Ticks, Number = number };
        Save(profileId, document);
        SyncJournal(profileId);
        return true;
    }

    /// <summary>Forgets a loaded character's progress in a story, so it can be started again.</summary>
    public bool TryResetStory(int profileId, ProtoId<NCStorylinePrototype> storyId)
    {
        if (!_states.TryGetValue(profileId, out var document) || !document.Stories.Remove(storyId.Id))
            return false;

        Save(profileId, document);
        SyncJournal(profileId);
        return true;
    }

    public bool TrySetFlag(int profileId, string flag, bool value)
    {
        if (!_states.TryGetValue(profileId, out var document) || string.IsNullOrWhiteSpace(flag))
            return false;

        if (value ? document.Flags.Add(flag) : document.Flags.Remove(flag))
            Save(profileId, document);
        return true;
    }

    #endregion

    #region Helpers

    private NCActiveWorldTime? Now()
    {
        return _worldTime.TryGetCurrentTime(out _, out var now) ? now : null;
    }

    private static bool FlagsAllow(StoryDocument document, List<string> required, List<string> forbidden)
    {
        return required.All(document.Flags.Contains) && !forbidden.Any(document.Flags.Contains);
    }

    private string FixerNames(NCStoryChapter chapter)
    {
        var names = chapter.Options
            .Select(option => _prototypes.TryIndex(option.Mission, out var mission) &&
                              _prototypes.TryIndex(mission.Fixer, out var fixer)
                ? Loc.GetString(fixer.Name)
                : null)
            .OfType<string>()
            .Distinct();
        return string.Join(", ", names);
    }

    private void Message(int profileId, string message)
    {
        foreach (var session in _players.Sessions)
        {
            if (session.AttachedEntity is { } entity &&
                _reputation.TryGetProfile(entity, out var sessionProfile) &&
                sessionProfile == profileId)
            {
                _chat.DispatchServerMessage(session, message);
                return;
            }
        }
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<NCStorylinePrototype>() || args.WasModified<NCFixerMissionPrototype>())
            Validate();
    }

    /// <summary>Logs broken story links at load, before a player walks into them.</summary>
    private void Validate()
    {
        var owners = new Dictionary<string, string>();
        foreach (var story in _prototypes.EnumeratePrototypes<NCStorylinePrototype>())
        {
            if (story.Chapters.Count == 0)
                Log.Error($"Story {story.ID} has no chapters.");

            var ids = new HashSet<string>();
            foreach (var chapter in story.Chapters)
            {
                if (!ids.Add(chapter.Id))
                    Log.Error($"Story {story.ID} has two chapters {chapter.Id}.");
                if (chapter.Options.Count == 0)
                    Log.Error($"Story {story.ID} chapter {chapter.Id} has no options.");

                foreach (var option in chapter.Options)
                {
                    if (!_prototypes.TryIndex(option.Mission, out var mission))
                    {
                        Log.Error($"Story {story.ID} chapter {chapter.Id} uses missing mission {option.Mission}.");
                        continue;
                    }

                    if (mission.Weight > 0)
                        Log.Warning($"Story mission {mission.ID} also has weight {mission.Weight} in its fixer's random pool.");
                    if (owners.TryGetValue(mission.ID, out var other) && other != $"{story.ID}/{chapter.Id}")
                        Log.Error($"Mission {mission.ID} is used by both {other} and {story.ID}/{chapter.Id}.");
                    owners[mission.ID] = $"{story.ID}/{chapter.Id}";

                    if (option.Next is { } next && story.GetChapter(next) == null)
                        Log.Error($"Story {story.ID} chapter {chapter.Id} leads to missing chapter {next}.");
                    if (option.OnFail == NCStoryFailure.Branch &&
                        (option.FailNext is not { } failNext || story.GetChapter(failNext) == null))
                    {
                        Log.Error($"Story {story.ID} chapter {chapter.Id} branches on failure to a missing chapter.");
                    }
                }

                if (chapter.Options.GroupBy(option => option.Mission).Any(group => group.Count() > 1))
                    Log.Error($"Story {story.ID} chapter {chapter.Id} uses one mission for two options.");
            }
        }
    }

    #endregion

    private enum StoryStatus : byte
    {
        Active,
        Completed,
        Ended,
    }

    private sealed class StoryDocument
    {
        public int Version { get; set; } = DocumentVersion;
        public Dictionary<string, StoryProgress> Stories { get; set; } = new();
        public HashSet<string> Flags { get; set; } = new();
    }

    private sealed class StoryProgress
    {
        public string Chapter { get; set; } = string.Empty;
        public StoryStatus Status { get; set; } = StoryStatus.Active;

        /// <summary>Active world ticks from which the chapter is offered.</summary>
        public long AvailableAt { get; set; }

        /// <summary>The chapter's place in this character's walk through the story, shown as its number.</summary>
        public int Number { get; set; } = 1;

        /// <summary>The chapter is waiting and the player has not yet been told it is open.</summary>
        public bool Pending { get; set; }
    }
}
