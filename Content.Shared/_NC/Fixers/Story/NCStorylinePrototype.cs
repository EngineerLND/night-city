// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._NC.Fixers.Story;

/// <summary>
/// A story told over several jobs, possibly by several fixers. The character walks it chapter by chapter; each
/// chapter is one ordinary fixer mission done within a round, and the progress between chapters persists, so a
/// story started in one round goes on in the next. The first chapter in the list is where the story starts.
/// Missions used by a story should have weight 0 so they never turn up in a fixer's random pool.
/// </summary>
[Prototype("ncStoryline")]
public sealed partial class NCStorylinePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField]
    public LocId? Description;

    /// <summary>Street reputation needed before the first chapter is offered.</summary>
    [DataField]
    public int MinimumReputation;

    /// <summary>Story flags the character needs before the first chapter is offered.</summary>
    [DataField]
    public List<string> RequiredFlags = new();

    /// <summary>Story flags that keep the story from being offered at all.</summary>
    [DataField]
    public List<string> ForbiddenFlags = new();

    [DataField(required: true)]
    public List<NCStoryChapter> Chapters = new();

    public NCStoryChapter? GetChapter(string id)
    {
        foreach (var chapter in Chapters)
        {
            if (chapter.Id == id)
                return chapter;
        }

        return null;
    }
}

/// <summary>One step of a story: one or more ways forward, each an ordinary fixer mission.</summary>
[DataDefinition]
public sealed partial class NCStoryChapter
{
    /// <summary>Unique inside its story; the next and fail links point at it.</summary>
    [DataField(required: true)]
    public string Id = string.Empty;

    /// <summary>Chapter heading shown above the job, such as "Chapter 2: The shard".</summary>
    [DataField]
    public LocId? Title;

    /// <summary>Active world time the character waits after reaching this chapter before it is offered.</summary>
    [DataField]
    public TimeSpan Delay = TimeSpan.Zero;

    /// <summary>
    /// How the chapter begins: at a meeting with its fixer, or with a call that starts the job wherever the
    /// character is. A chapter with several options is always met in person, so the choice is made at a fixer.
    /// </summary>
    [DataField]
    public NCStoryStart Start = NCStoryStart.Meeting;

    /// <summary>
    /// The ways forward. One option is a plain chapter; several are a choice, and the job the character takes
    /// decides the branch. Options can sit with different fixers.
    /// </summary>
    [DataField(required: true)]
    public List<NCStoryOption> Options = new();
}

/// <summary>What happens to the story when its chapter job fails or is abandoned.</summary>
public enum NCStoryFailure : byte
{
    /// <summary>The same chapter is offered again after <see cref="NCStoryOption.RetryDelay"/>.</summary>
    Retry,

    /// <summary>The story goes on at <see cref="NCStoryOption.FailNext"/>.</summary>
    Branch,

    /// <summary>The story is over for this character.</summary>
    End,
}

[DataDefinition]
public sealed partial class NCStoryOption
{
    [DataField(required: true)]
    public ProtoId<NCFixerMissionPrototype> Mission;

    /// <summary>The choice as the player sees it when a chapter has several options.</summary>
    [DataField]
    public LocId? Choice;

    /// <summary>The chapter after this job succeeds; none ends the story.</summary>
    [DataField]
    public string? Next;

    /// <summary>Text the character receives when this job ends the story.</summary>
    [DataField]
    public LocId? Ending;

    [DataField]
    public NCStoryFailure OnFail = NCStoryFailure.Retry;

    [DataField]
    public string? FailNext;

    /// <summary>Retry only: active world time before the chapter is offered again.</summary>
    [DataField]
    public TimeSpan RetryDelay = TimeSpan.Zero;

    /// <summary>Text the character receives when this job fails and the story does not simply retry.</summary>
    [DataField]
    public LocId? FailText;

    /// <summary>Flags the character gains when this job succeeds.</summary>
    [DataField]
    public List<string> SetFlags = new();

    /// <summary>Flags set when this job fails.</summary>
    [DataField]
    public List<string> FailFlags = new();

    /// <summary>Flags the character needs for this option to be offered.</summary>
    [DataField]
    public List<string> RequiredFlags = new();

    /// <summary>Flags that hide this option.</summary>
    [DataField]
    public List<string> ForbiddenFlags = new();

    /// <summary>What the fixer says when this option is offered, played as a dialogue scene.</summary>
    [DataField]
    public List<NCSceneLine> Scene = new();
}

/// <summary>How a story chapter begins.</summary>
public enum NCStoryStart : byte
{
    /// <summary>The character goes to the fixer; the job starts when they talk.</summary>
    Meeting,

    /// <summary>The fixer calls; the job starts wherever the character is.</summary>
    Call,
}

/// <summary>Who says a line of a dialogue scene.</summary>
[Serializable, NetSerializable]
public enum NCSceneSpeaker : byte
{
    Fixer,
    Player,
    Narrator,
}

/// <summary>One line of a dialogue scene.</summary>
[DataDefinition, Serializable, NetSerializable]
public sealed partial class NCSceneLine
{
    [DataField]
    public NCSceneSpeaker Speaker = NCSceneSpeaker.Fixer;

    [DataField(required: true)]
    public LocId Text;
}

/// <summary>A story chapter option a fixer can give this character now.</summary>
[Serializable, NetSerializable]
public sealed record NCFixerStoryOffer(ProtoId<NCStorylinePrototype> Storyline, string Chapter, int Option, int ChapterNumber);

/// <summary>Takes a story chapter option at a fixer.</summary>
[Serializable, NetSerializable]
public sealed class NCFixerAcceptStoryMessage(ProtoId<NCStorylinePrototype> storyline, string chapter, int option)
    : BoundUserInterfaceMessage
{
    public readonly ProtoId<NCStorylinePrototype> Storyline = storyline;
    public readonly string Chapter = chapter;
    public readonly int Option = option;
}
