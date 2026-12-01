// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Robust.Shared.Serialization;

namespace Content.Shared._NC.Fixers.Conversation;

[Serializable, NetSerializable]
public enum NCConversationUiKey : byte
{
    Key,
}

/// <summary>One line the talker can say; text is a localization id.</summary>
[Serializable, NetSerializable]
public sealed record NCConversationChoice(int Index, string Text, long Cost, bool Challenge);

/// <summary>
/// What every talker's window shows. Kept as the window's state, so a window that opens gets it at once instead of
/// a message that could arrive before the window does. Line and Reply are localization ids.
/// </summary>
[Serializable, NetSerializable]
public sealed class NCConversationState(
    string speaker,
    string line,
    string? reply,
    int rapport,
    int goal,
    List<NCConversationChoice> choices,
    bool challenge,
    NCConversationOutcome outcome) : BoundUserInterfaceState
{
    public readonly string Speaker = speaker;
    public readonly string Line = line;
    public readonly string? Reply = reply;
    public readonly int Rapport = rapport;
    public readonly int Goal = goal;
    public readonly List<NCConversationChoice> Choices = choices;

    /// <summary>A challenge fight is on; the talk waits for it.</summary>
    public readonly bool Challenge = challenge;

    public readonly NCConversationOutcome Outcome = outcome;
}

[Serializable, NetSerializable]
public sealed class NCConversationChooseMessage(int option) : BoundUserInterfaceMessage
{
    public readonly int Option = option;
}
