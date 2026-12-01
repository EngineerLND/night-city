// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._NC.Fixers.Story;

/// <summary>
/// The stories a character is walking, as their job window shows them: where each one stands and what to do now.
/// It only ever names the chapter at hand and the ways forward from it, never what lies further on. Sent to the
/// owner only.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class NCStoryJournalComponent : Component
{
    public override bool SendOnlyToOwner => true;

    [AutoNetworkedField]
    public List<NCStoryJournalEntry> Entries = new();

    /// <summary>The job window button, given while the character has no job of their own to show it.</summary>
    [DataField]
    public EntProtoId Action = "NCActionMissionInfo";

    [AutoNetworkedField]
    public EntityUid? ActionEntity;
}

/// <summary>What the character has to do now in a story.</summary>
[Serializable, NetSerializable]
public enum NCStoryStep : byte
{
    /// <summary>Go and see the fixer of the chapter.</summary>
    Meeting,

    /// <summary>Several ways forward, each with its own fixer.</summary>
    Choice,

    /// <summary>The chapter's job is under way.</summary>
    Working,

    /// <summary>Lie low; the next step comes later.</summary>
    Waiting,

    /// <summary>A fixer will call once the character is free.</summary>
    Call,

    /// <summary>The story belongs to an employer's people; it goes on once the character works for them again.</summary>
    OffDuty,
}

/// <summary>
/// One way forward from a chapter: who gives it and where they are. What the way is stays out of the journal: the
/// player learns it from the fixer's scene, so a choice is not given away before the talk.
/// </summary>
[Serializable, NetSerializable]
public sealed record NCStoryJournalOption(ProtoId<NCFixerPrototype> Fixer, NCMissionPlace? Place);

[Serializable, NetSerializable]
public sealed record NCStoryJournalEntry(
    ProtoId<NCStorylinePrototype> Story,
    string Chapter,
    int Number,
    NCStoryStep Step,
    TimeSpan? ReadyAt,
    bool Busy,
    List<NCStoryJournalOption> Options)
{
    public bool SameAs(NCStoryJournalEntry other)
    {
        if (Story != other.Story || Chapter != other.Chapter || Number != other.Number || Step != other.Step ||
            Busy != other.Busy || Options.Count != other.Options.Count)
        {
            return false;
        }

        // A countdown moving by a second is not a change worth sending.
        if (ReadyAt.HasValue != other.ReadyAt.HasValue ||
            ReadyAt is { } a && other.ReadyAt is { } b && Math.Abs((a - b).TotalSeconds) > 5)
        {
            return false;
        }

        for (var i = 0; i < Options.Count; i++)
        {
            if (Options[i] != other.Options[i])
                return false;
        }

        return true;
    }
}

/// <summary>Server to the player: a dialogue scene to play, with the ways forward it ends on.</summary>
[Serializable, NetSerializable]
public sealed class NCStorySceneEvent(
    ProtoId<NCStorylinePrototype>? story,
    LocId? title,
    ProtoId<NCFixerPrototype>? fixer,
    NetEntity? fixerEntity,
    List<NCSceneLine> lines,
    List<NCStorySceneChoice> choices,
    NetEntity? protagonist = null) : EntityEventArgs
{
    public readonly ProtoId<NCStorylinePrototype>? Story = story;
    public readonly LocId? Title = title;
    public readonly ProtoId<NCFixerPrototype>? Fixer = fixer;

    /// <summary>The fixer standing in front of the player, drawn live when it is in view.</summary>
    public readonly NetEntity? FixerEntity = fixerEntity;

    public readonly List<NCSceneLine> Lines = lines;
    public readonly List<NCStorySceneChoice> Choices = choices;

    /// <summary>
    /// Whose story it is, when a crewmate watches it: the player's lines are drawn as that character. Null means
    /// the viewer's own story.
    /// </summary>
    public readonly NetEntity? Protagonist = protagonist;
}

/// <summary>A way forward a scene ends on: taking one option of a story chapter.</summary>
[Serializable, NetSerializable]
public sealed record NCStorySceneChoice(ProtoId<NCStorylinePrototype> Story, string Chapter, int Option, LocId Text);

/// <summary>Player to the server: takes the option a scene ended on.</summary>
[Serializable, NetSerializable]
public sealed class NCStorySceneChoiceEvent(ProtoId<NCStorylinePrototype> story, string chapter, int option) : EntityEventArgs
{
    public readonly ProtoId<NCStorylinePrototype> Story = story;
    public readonly string Chapter = chapter;
    public readonly int Option = option;
}
