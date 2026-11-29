// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Robust.Shared.Prototypes;

namespace Content.Shared._NC.Fixers.Conversation;

/// <summary>
/// A conversation with an NPC that has to go well: impressing someone, bargaining, selling a story. The talkers
/// pick what to say; each line can land or fall flat, which moves a rapport counter. Reaching the goal wins the
/// talk, sinking to the floor loses it, and some lines end it on the spot or start a fight. Gestures can cost
/// money or call for a fight with somebody else.
/// </summary>
[Prototype("ncConversation")]
public sealed partial class NCConversationPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>Rapport that wins the conversation.</summary>
    [DataField]
    public int Goal = 3;

    /// <summary>Rapport at or below which the conversation is lost.</summary>
    [DataField]
    public int FailAt = -2;

    /// <summary>The node the conversation opens with.</summary>
    [DataField(required: true)]
    public string Start = string.Empty;

    [DataField(required: true)]
    public List<NCConversationNode> Nodes = new();

    /// <summary>What the NPC says when the talk is won.</summary>
    [DataField]
    public LocId? Won;

    /// <summary>What the NPC says when the talk is lost.</summary>
    [DataField]
    public LocId? Lost;

    /// <summary>What sinking to the rapport floor does: the talk is lost, or it turns into a fight.</summary>
    [DataField]
    public NCConversationEffect LostEffect = NCConversationEffect.Lose;

    public NCConversationNode? GetNode(string id)
    {
        foreach (var node in Nodes)
        {
            if (node.Id == id)
                return node;
        }

        return null;
    }
}

[DataDefinition]
public sealed partial class NCConversationNode
{
    [DataField(required: true)]
    public string Id = string.Empty;

    /// <summary>What the NPC says while the conversation is at this node.</summary>
    [DataField(required: true)]
    public LocId Line;

    /// <summary>
    /// A pause with nothing to say: the talk waits here until something outside moves it on, and having no
    /// lines left does not lose it.
    /// </summary>
    [DataField]
    public bool Wait;

    [DataField]
    public List<NCConversationOption> Options = new();
}

/// <summary>What a line does to the conversation besides rapport, once it lands.</summary>
public enum NCConversationEffect : byte
{
    None,

    /// <summary>The conversation is won right away.</summary>
    Win,

    /// <summary>The conversation is lost right away.</summary>
    Lose,

    /// <summary>The NPC and everyone guarding it turn on the speaker.</summary>
    Hostile,
}

[DataDefinition]
public sealed partial class NCConversationOption
{
    /// <summary>What the talker says.</summary>
    [DataField(required: true)]
    public LocId Text;

    /// <summary>Rapport gained when the line lands.</summary>
    [DataField]
    public int Rapport = 1;

    /// <summary>Rapport lost when the line falls flat.</summary>
    [DataField]
    public int Penalty = 1;

    /// <summary>How likely the line lands, before street reputation.</summary>
    [DataField]
    public float Chance = 1f;

    /// <summary>Added to the chance per street reputation level of the speaker: a known name talks easier.</summary>
    [DataField]
    public float ChancePerLevel = 0.05f;

    /// <summary>Eurodollars taken from the speaker's bank account for the gesture, whether it lands or not.</summary>
    [DataField]
    public long Cost;

    /// <summary>The NPC's answer when the line lands.</summary>
    [DataField]
    public LocId? Success;

    /// <summary>The NPC's answer when the line falls flat.</summary>
    [DataField]
    public LocId? Failure;

    /// <summary>Node after the line lands; none stays at the current node.</summary>
    [DataField]
    public string? Next;

    /// <summary>Node after the line falls flat; none stays at the current node.</summary>
    [DataField]
    public string? FailNext;

    /// <summary>The line can be said again; otherwise it is gone once said.</summary>
    [DataField]
    public bool Repeatable;

    [DataField]
    public NCConversationEffect Effect = NCConversationEffect.None;

    /// <summary>What happens when the line falls flat, besides the penalty.</summary>
    [DataField]
    public NCConversationEffect FailEffect = NCConversationEffect.None;

    /// <summary>
    /// A challenge: this somebody steps up to fight the speaker. The line lands when the opponent goes down and
    /// falls flat when the speaker does.
    /// </summary>
    [DataField]
    public EntProtoId? Opponent;
}
