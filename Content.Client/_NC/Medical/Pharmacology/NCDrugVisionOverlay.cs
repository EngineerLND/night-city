// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using System.Numerics;
using Content.Shared._NC.Medical.Pharmacology;
using Content.Shared.CCVar;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._NC.Medical.Pharmacology;

/// <summary>
/// Draws what the local player's compounds do to their sight. It eases towards the values the server sends, so a
/// dose comes on over a few seconds and fades the same way, and it honours the reduced-motion setting.
/// </summary>
public sealed partial class NCDrugVisionOverlay : Overlay
{
    private static readonly ProtoId<ShaderPrototype> Shader = "NCDrugVision";

    /// <summary>Share of the way to the target covered per second.</summary>
    private const float EaseRate = 0.6f;

    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IConfigurationManager _config = default!;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;
    public override bool RequestScreenTexture => true;

    private readonly ShaderInstance _shader;
    private readonly float[] _current = new float[Enum.GetValues<NCDrugVisualEffect>().Length];
    private float _time;

    public NCDrugVisionOverlay()
    {
        IoCManager.InjectDependencies(this);
        _shader = _prototypes.Index(Shader).InstanceUnique();
    }

    private float this[NCDrugVisualEffect effect] => _current[(int) effect];

    protected override void FrameUpdate(FrameEventArgs args)
    {
        _time += args.DeltaSeconds;
        _entities.TryGetComponent<NCDrugVisualsComponent>(_player.LocalEntity, out var visuals);
        var step = Math.Clamp(EaseRate * args.DeltaSeconds, 0f, 1f);
        foreach (var effect in Enum.GetValues<NCDrugVisualEffect>())
        {
            var target = visuals != null && visuals.Intensities.TryGetValue(effect, out var value)
                ? Math.Clamp(value, 0f, 1f)
                : 0f;
            ref var current = ref _current[(int) effect];
            current += (target - current) * step;
            if (MathF.Abs(current) < 0.001f && target <= 0f)
                current = 0f;
        }
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        if (!_entities.TryGetComponent(_player.LocalEntity, out EyeComponent? eye) || args.Viewport.Eye != eye.Eye)
            return false;

        foreach (var value in _current)
        {
            if (value > 0.005f)
                return true;
        }

        return false;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (ScreenTexture == null)
            return;

        // Reduced motion keeps the colours and the dark edges but stills everything that moves.
        var motion = _config.GetCVar(CCVars.ReducedMotion) ? 0f : 1f;
        var tint = new Vector3(
            1f + this[NCDrugVisualEffect.TintRed] - 0.5f * (this[NCDrugVisualEffect.TintBlue] + this[NCDrugVisualEffect.TintGreen]),
            1f + this[NCDrugVisualEffect.TintGreen] - 0.5f * (this[NCDrugVisualEffect.TintRed] + this[NCDrugVisualEffect.TintBlue]),
            1f + this[NCDrugVisualEffect.TintBlue] - 0.5f * (this[NCDrugVisualEffect.TintRed] + this[NCDrugVisualEffect.TintGreen]));
        var tintStrength = Math.Clamp(
            this[NCDrugVisualEffect.TintRed] + this[NCDrugVisualEffect.TintBlue] + this[NCDrugVisualEffect.TintGreen],
            0f,
            1f);

        _shader.SetParameter("SCREEN_TEXTURE", ScreenTexture);
        _shader.SetParameter("time", _time * motion);
        _shader.SetParameter("wobble", this[NCDrugVisualEffect.Wobble] * motion);
        _shader.SetParameter("rainbow", this[NCDrugVisualEffect.Rainbow]);
        _shader.SetParameter("desaturate", this[NCDrugVisualEffect.Desaturate]);
        _shader.SetParameter("tunnel", this[NCDrugVisualEffect.Tunnel]);
        _shader.SetParameter("blur", this[NCDrugVisualEffect.RadialBlur] * motion);
        _shader.SetParameter("chromatic", this[NCDrugVisualEffect.Chromatic]);
        _shader.SetParameter("tint", tint);
        _shader.SetParameter("tintStrength", tintStrength * 0.6f);
        _shader.SetParameter("pulse", this[NCDrugVisualEffect.Pulse] * motion);

        var handle = args.WorldHandle;
        handle.UseShader(_shader);
        handle.DrawRect(args.WorldBounds, Color.White);
        handle.UseShader(null);
    }
}
