// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Numerics;
using Content.Shared._NC.Vehicle.AV.Components;
using Content.Shared.Doors.Components;
using Robust.Client.GameObjects;
using Robust.Client.Player;

namespace Content.Client._NC.Vehicle.AV.Visuals;

/// <summary>
/// Shows an AV's hull to everyone outside it and its cabin to whoever is aboard; open side shutters show on the
/// hull on the side they are on. Outsiders do not see the cabin's fixtures either, so walls never stick out from
/// under the hull's silhouette.
/// </summary>
public sealed partial class NCAVHullVisualSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private SpriteSystem _sprites = default!;
    [Dependency] private Robust.Shared.Timing.IGameTiming _timing = default!;

    private static readonly TimeSpan CabinRefresh = TimeSpan.FromSeconds(1);

    /// <summary>How much bigger the hull looks at the top of a level than on the ground.</summary>
    private const float AltitudeScale = 0.07f;

    /// <summary>How fast the drawn altitude follows the real one, per second.</summary>
    private const float AltitudeFollow = 3.5f;

    /// <summary>Drawn altitude of each hull, eased toward the AV's height so climbs and level changes glide.</summary>
    private readonly Dictionary<EntityUid, float> _altitude = new();

    /// <summary>Whether each AV grid's cabin was last shown, and when it was last refreshed.</summary>
    private readonly Dictionary<EntityUid, (bool Shown, TimeSpan At)> _cabins = new();

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);
        // The gunner sees the AV from outside: the hull stays closed over the cabin for them.
        var aboard = _player.LocalEntity is { } local && !HasComp<NCAVGunnerViewComponent>(local)
            ? Transform(local).GridUid
            : null;

        var hulls = EntityQueryEnumerator<NCAVHullComponent, SpriteComponent, TransformComponent>();
        while (hulls.MoveNext(out var uid, out _, out var sprite, out var xform))
        {
            var outside = xform.GridUid == null || xform.GridUid != aboard;
            var left = false;
            var right = false;
            if (outside && xform.GridUid is { } grid)
            {
                var shutters = EntityQueryEnumerator<NCAVShutterComponent, DoorComponent, TransformComponent>();
                while (shutters.MoveNext(out _, out var door, out var doorXform))
                {
                    if (doorXform.GridUid != grid || door.State == DoorState.Closed)
                        continue;

                    if (doorXform.LocalPosition.X < xform.LocalPosition.X)
                        left = true;
                    else
                        right = true;
                }
            }

            if (xform.GridUid is { } cabinGrid)
                RefreshCabin(cabinGrid, uid, !outside);

            UpdateAltitude((uid, sprite), xform, frameTime);
            SetVisible((uid, sprite), NCAVHullLayers.Roof, outside);
            SetVisible((uid, sprite), NCAVHullLayers.DoorLeft, left);
            SetVisible((uid, sprite), NCAVHullLayers.DoorRight, right);
        }
    }

    /// <summary>
    /// Climbing toward the camera grows the hull a little; a hovering AV bobs gently. The drawn altitude eases toward
    /// the real one, so take-off, touchdown and level changes glide instead of snapping.
    /// </summary>
    private void UpdateAltitude(Entity<SpriteComponent> hull, TransformComponent xform, float frameTime)
    {
        var target = 0f;
        var airborne = false;
        if (xform.GridUid is { } grid && TryComp<NCAVComponent>(grid, out var av) && av.Airborne)
        {
            airborne = true;
            target = Math.Clamp(av.Height, 0f, 1f);
        }

        var drawn = _altitude.GetValueOrDefault(hull.Owner, target);
        drawn += (target - drawn) * Math.Min(1f, AltitudeFollow * frameTime);
        _altitude[hull.Owner] = drawn;

        var bob = airborne ? MathF.Sin((float) _timing.RealTime.TotalSeconds * 1.7f + hull.Owner.Id) * 0.012f : 0f;
        _sprites.SetScale((hull.Owner, hull.Comp), new Vector2(1f + drawn * AltitudeScale + bob));
    }

    /// <summary>Shows or hides the anchored fixtures of an AV's cabin; rechecked now and then for new ones.</summary>
    private void RefreshCabin(EntityUid grid, EntityUid hull, bool shown)
    {
        if (_cabins.TryGetValue(grid, out var last) && last.Shown == shown && _timing.RealTime - last.At < CabinRefresh)
            return;

        _cabins[grid] = (shown, _timing.RealTime);
        var children = Transform(grid).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (child == hull || !Transform(child).Anchored || !TryComp<SpriteComponent>(child, out var sprite))
                continue;

            _sprites.SetVisible((child, sprite), shown);
        }
    }

    private void SetVisible(Entity<SpriteComponent> sprite, NCAVHullLayers key, bool visible)
    {
        if (_sprites.LayerMapTryGet((sprite.Owner, sprite.Comp), key, out var layer, false))
            _sprites.LayerSetVisible((sprite.Owner, sprite.Comp), layer, visible);
    }
}
