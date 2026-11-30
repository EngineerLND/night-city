// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Content.Shared._NC.Fixers;
using Content.Shared._NC.Fixers.Story;
using Robust.Client.Player;

namespace Content.Client._NC.Fixers;

/// <summary>
/// Opens the local player's own job window from its action and keeps it current: the job taken, and the stories
/// under way with what to do now in each.
/// </summary>
public sealed partial class NCMissionInfoSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;

    private NCMissionInfoWindow? _window;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<NCActiveMissionComponent, NCOpenMissionInfoEvent>(OnOpen);
        SubscribeLocalEvent<NCActiveMissionComponent, AfterAutoHandleStateEvent>(OnState);
        SubscribeLocalEvent<NCActiveMissionComponent, ComponentRemove>(OnRemove);
        SubscribeLocalEvent<NCStoryJournalComponent, NCOpenMissionInfoEvent>(OnOpenJournal);
        SubscribeLocalEvent<NCStoryJournalComponent, AfterAutoHandleStateEvent>(OnJournalState);
        SubscribeLocalEvent<NCStoryJournalComponent, ComponentRemove>(OnJournalRemove);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _window?.Close();
    }

    private void OnOpen(Entity<NCActiveMissionComponent> ent, ref NCOpenMissionInfoEvent args)
    {
        Toggle(ent.Owner, ref args);
    }

    private void OnOpenJournal(Entity<NCStoryJournalComponent> ent, ref NCOpenMissionInfoEvent args)
    {
        Toggle(ent.Owner, ref args);
    }

    private void Toggle(EntityUid body, ref NCOpenMissionInfoEvent args)
    {
        if (args.Handled || _player.LocalEntity != body)
            return;
        args.Handled = true;

        if (_window is { IsOpen: true })
        {
            _window.Close();
            return;
        }

        _window ??= CreateWindow();
        Refresh(body);
        _window.OpenCentered();
    }

    private void OnState(Entity<NCActiveMissionComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        Refresh(ent.Owner);
    }

    private void OnJournalState(Entity<NCStoryJournalComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        Refresh(ent.Owner);
    }

    private void OnRemove(Entity<NCActiveMissionComponent> ent, ref ComponentRemove args)
    {
        if (_player.LocalEntity == ent.Owner && _window is { IsOpen: true })
            _window.UpdateState(null, CompOrNull<NCStoryJournalComponent>(ent));
    }

    private void OnJournalRemove(Entity<NCStoryJournalComponent> ent, ref ComponentRemove args)
    {
        if (_player.LocalEntity == ent.Owner && _window is { IsOpen: true })
            _window.UpdateState(CompOrNull<NCActiveMissionComponent>(ent), null);
    }

    private void Refresh(EntityUid body)
    {
        if (_player.LocalEntity != body || _window is not { IsOpen: true } && _window == null)
            return;

        _window?.UpdateState(CompOrNull<NCActiveMissionComponent>(body), CompOrNull<NCStoryJournalComponent>(body));
    }

    private NCMissionInfoWindow CreateWindow()
    {
        var window = new NCMissionInfoWindow();
        window.OnClose += () => _window = null;
        return window;
    }
}
