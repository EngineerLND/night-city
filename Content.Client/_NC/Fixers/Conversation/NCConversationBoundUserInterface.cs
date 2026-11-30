// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using Content.Shared._NC.Fixers.Conversation;
using Robust.Client.UserInterface;

namespace Content.Client._NC.Fixers.Conversation;

public sealed class NCConversationBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private NCConversationWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<NCConversationWindow>();
        _window.OnChoose += option => SendMessage(new NCConversationChooseMessage(option));
        _window.SetPartner(Owner);
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);
        if (message is NCConversationUpdateMessage update)
            _window?.UpdateState(update);
    }
}
