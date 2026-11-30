// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Content.Shared._NC.Fixers;
using Content.Shared._NC.Fixers.Story;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Client._NC.Fixers.Dialogue;

/// <summary>
/// Plays the story scenes the server sends in a visual novel window. The fixer is drawn from its portrait when it
/// has one, else from the fixer standing in view, else from a stand-in of its own prototype made only for the
/// window.
/// </summary>
public sealed partial class NCStorySceneSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    private NCStorySceneWindow? _window;
    private EntityUid? _standIn;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<NCStorySceneEvent>(OnScene);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _window?.Close();
        DropStandIn();
    }

    private void OnScene(NCStorySceneEvent scene)
    {
        DropStandIn();
        var portrait = ResolvePortrait(scene);
        // A crewmate watching someone else's story sees that character speak the player's lines.
        var player = scene.Protagonist is { } protagonist && TryGetEntity(protagonist, out var hero)
            ? hero
            : _player.LocalEntity;
        var playerName = player is { } body ? Name(body) : null;

        if (_window == null)
        {
            _window = new NCStorySceneWindow();
            _window.OnChoose += choice => RaiseNetworkEvent(new NCStorySceneChoiceEvent(choice.Story, choice.Chapter, choice.Option));
            _window.OnClose += () =>
            {
                _window = null;
                DropStandIn();
            };
        }

        _window.Play(scene, portrait, player, playerName);
        _window.OpenCentered();
    }

    private (EntityUid? Entity, Texture? Texture) ResolvePortrait(NCStorySceneEvent scene)
    {
        if (scene.Fixer is not { } fixerId || !_prototypes.TryIndex(fixerId, out var fixer))
            return (null, null);

        if (fixer.Portrait is { } portrait)
            return (null, _sprite.Frame0(portrait));

        if (scene.FixerEntity is { } net && TryGetEntity(net, out var live) && HasComp<SpriteComponent>(live))
            return (live, null);

        if (!_prototypes.HasIndex<EntityPrototype>(fixerId.Id))
            return (null, null);

        _standIn = Spawn(fixerId.Id, MapCoordinates.Nullspace);
        return (_standIn, null);
    }

    private void DropStandIn()
    {
        if (_standIn is { } standIn && !TerminatingOrDeleted(standIn))
            QueueDel(standIn);
        _standIn = null;
    }
}
