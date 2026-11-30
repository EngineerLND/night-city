// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using System.Numerics;
using Content.Shared._NC.Vehicle.AV.Components;
using Robust.Client.GameObjects;
using Robust.Shared.Timing;

namespace Content.Client._NC.Vehicle.AV.Visuals;

/// <summary>
/// Draws an anti-AV EMP pulse: a bright flash at the emitter, the main ring racing out to the pulse's reach and a
/// fainter echo ring trailing it, all fading as they spread.
/// </summary>
public sealed partial class NCAVEmpWaveVisualSystem : EntitySystem
{
    /// <summary>How far behind the main ring the echo trails, as a share of the wave's time.</summary>
    private const float EchoLag = 0.25f;

    /// <summary>How long the flash at the emitter lasts, as a share of the wave's time.</summary>
    private const float FlashShare = 0.35f;

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);
        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<NCAVEmpWaveComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out var wave, out var sprite))
        {
            Entity<SpriteComponent?> ent = (uid, sprite);
            var duration = Math.Max(wave.Duration, 0.05f);
            var t = (float) (now - wave.Start).TotalSeconds / duration;
            var unit = Math.Max(wave.TextureRadius, 0.01f);

            SetRing(ent, NCAVEmpWaveLayers.Ring, t, wave.Radius / unit, 1f);
            SetRing(ent, NCAVEmpWaveLayers.Echo, t - EchoLag, wave.Radius * 0.85f / unit, 0.55f);

            var flash = Math.Clamp(t / FlashShare, 0f, 1f);
            if (_sprite.LayerMapTryGet(ent, NCAVEmpWaveLayers.Flash, out var flashIndex, false))
            {
                _sprite.LayerSetVisible(ent, flashIndex, flash < 1f);
                _sprite.LayerSetScale(ent, flashIndex, Vector2.One * (0.6f + flash * 1.8f));
                _sprite.LayerSetColor(ent, flashIndex, Color.White.WithAlpha(1f - flash));
            }
        }
    }

    /// <summary>A ring at progress <paramref name="t"/>: it eases out to its full scale and fades as it goes.</summary>
    private void SetRing(Entity<SpriteComponent?> ent, NCAVEmpWaveLayers layer, float t, float fullScale, float alpha)
    {
        if (!_sprite.LayerMapTryGet(ent, layer, out var index, false))
            return;

        var visible = t is > 0f and < 1f;
        _sprite.LayerSetVisible(ent, index, visible);
        if (!visible)
            return;

        // Fast at first, slowing as it reaches the edge of the pulse.
        var eased = 1f - (1f - t) * (1f - t);
        _sprite.LayerSetScale(ent, index, Vector2.One * MathF.Max(0.05f, eased * fullScale));
        _sprite.LayerSetColor(ent, index, Color.White.WithAlpha(alpha * (1f - t * t)));
    }
}
