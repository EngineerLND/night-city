// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using Content.Shared._NC.Cleanup;
using Robust.Client.UserInterface;

namespace Content.Client._NC.Cleanup;

public sealed class NCCleanupBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private NCCleanupWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<NCCleanupWindow>();
        _window.OnSend += () => SendMessage(new NCCleanupSendMessage());
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is NCCleanupUiState cleanupState)
            _window?.UpdateState(cleanupState);
    }
}
