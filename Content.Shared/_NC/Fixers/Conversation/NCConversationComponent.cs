// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Robust.Shared.Prototypes;

namespace Content.Shared._NC.Fixers.Conversation;

public enum NCConversationOutcome : byte
{
    Open,
    Won,
    Lost,
    Hostile,
}

/// <summary>An NPC players can talk to, and how the talk stands. The server runs it; clients see it in the window.</summary>
[RegisterComponent]
public sealed partial class NCConversationComponent : Component
{
    [DataField(required: true)]
    public ProtoId<NCConversationPrototype> Conversation;

    [ViewVariables]
    public string Node = string.Empty;

    [ViewVariables]
    public int Rapport;

    [ViewVariables]
    public NCConversationOutcome Outcome = NCConversationOutcome.Open;

    /// <summary>Lines already said, by node and option index.</summary>
    [ViewVariables]
    public readonly HashSet<(string Node, int Option)> Used = new();

    /// <summary>The NPC's answer to the last line.</summary>
    [ViewVariables]
    public LocId? Reply;

    /// <summary>A challenge in progress: who fights whom for which line.</summary>
    [ViewVariables]
    public EntityUid? Opponent;

    [ViewVariables]
    public EntityUid? Challenger;

    [ViewVariables]
    public int ChallengeOption = -1;

    /// <summary>Where the bout is fought: the arena marker, or by the partner's table without one.</summary>
    [ViewVariables]
    public Robust.Shared.Map.EntityCoordinates? ChallengeOrigin;
}

/// <summary>Raised on the NPC before a player starts talking to it; cancel to keep the window closed.</summary>
[ByRefEvent]
public record struct NCConversationAttemptEvent(EntityUid User, bool Cancelled = false, string? Reason = null);

/// <summary>Raised on the NPC when its conversation is won, lost or turns into a fight.</summary>
[ByRefEvent]
public readonly record struct NCConversationEndedEvent(EntityUid User, NCConversationOutcome Outcome);
