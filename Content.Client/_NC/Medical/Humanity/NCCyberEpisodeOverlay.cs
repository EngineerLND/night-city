// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
using System.Numerics;
using System.Linq;
using Content.Shared._NC.Medical.Humanity;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.Enums;

namespace Content.Client._NC.Medical.Humanity;

/// <summary>Owner-only perception. Synthetic images do not query hidden world entities or create gameplay objects.</summary>
public sealed class NCCyberEpisodeOverlay : Overlay
{
    private readonly NCCyberEpisodeClientSystem _system;
    private readonly Font _font;
    private readonly Font _title;
    private readonly Texture[] _stages;
    public override OverlaySpace Space => OverlaySpace.ScreenSpace;
    public NCCyberEpisodeOverlay(NCCyberEpisodeClientSystem system, IResourceCache resources)
    {
        _system = system;
        _font = new VectorFont(resources.GetResource<FontResource>("/Fonts/NotoSans/NotoSans-Regular.ttf"), 10);
        _title = new VectorFont(resources.GetResource<FontResource>("/Fonts/NotoSans/NotoSans-Regular.ttf"), 12);
        _stages = new[] { "stable", "warning", "crisis", "acute", "recovery" }.Select(name =>
            resources.GetResource<RSIResource>("/Textures/_NC/Interface/Cyberpsychosis/episodes.rsi").RSI[name].GetFrame(Robust.Shared.Graphics.RSI.RsiDirection.South, 0)).ToArray();
    }
    protected override void Draw(in OverlayDrawArgs args)
    {
        // A calm link stays out of the way: the panel only shows once stress or exhaustion builds up or an episode starts.
        if (_system.View is not { } view || view.Status.Stage == NCCyberCrisisStage.Stable &&
            (view.Status.Burden <= 0f || view.Status.Stress < 1f && view.Status.Exhaustion < 1f))
        {
            return;
        }

        var h = args.ScreenHandle;
        var bounds = args.ViewportBounds;
        var stage = view.Status.Stage;
        var color = stage switch
        {
            NCCyberCrisisStage.Warning => Color.FromHex("#E6C16B"),
            NCCyberCrisisStage.Crisis => Color.FromHex("#F58D54"),
            NCCyberCrisisStage.Acute => Color.FromHex("#ED5268"),
            _ => Color.FromHex("#62CEB9"),
        };
        var origin = new Vector2(bounds.Left + 74, bounds.Bottom - 190);
        h.DrawRect(UIBox2.FromDimensions(origin, new Vector2(250, 46)), Color.FromHex("#08141C").WithAlpha(.85f));
        h.DrawRect(UIBox2.FromDimensions(origin, new Vector2(2, 46)), color);
        h.DrawTextureRect(_stages[(int) stage], UIBox2.FromDimensions(origin + new Vector2(6, 7), new Vector2(32)));
        h.DrawString(_title, origin + new Vector2(44, 6), Loc.GetString(NCCyberEpisodeClientSystem.StageKey(stage)), color);
        h.DrawString(_font, origin + new Vector2(44, 24), Loc.GetString("nc-psychosis-hud", ("stress", MathF.Round(view.Status.Stress)),
            ("exhaustion", MathF.Round(view.Status.Exhaustion))), Color.LightGray);
        h.DrawRect(UIBox2.FromDimensions(origin + new Vector2(44, 39), new Vector2(196, 3)), Color.FromHex("#263B46"));
        h.DrawRect(UIBox2.FromDimensions(origin + new Vector2(44, 39), new Vector2(1.96f * view.Status.Stress, 3)), color);
        if (!_system.ReducedEffects && stage is NCCyberCrisisStage.Crisis or NCCyberCrisisStage.Acute)
        {
            var thickness = stage == NCCyberCrisisStage.Acute ? 12f : 5f;
            h.DrawRect(UIBox2.FromDimensions(new Vector2(bounds.Left, bounds.Top), new Vector2(thickness, bounds.Height)), color.WithAlpha(.35f));
            h.DrawRect(UIBox2.FromDimensions(new Vector2(bounds.Right - thickness, bounds.Top), new Vector2(thickness, bounds.Height)), color.WithAlpha(.35f));
        }
        if (_system.Symptom is not { } symptom || _system.SymptomRemaining <= 0f) return;
        var center = new Vector2(bounds.Left + bounds.Width * .5f, bounds.Top + bounds.Height * .5f);
        // No flashing, camera shake, full-screen blackout or UI input interception.
        h.DrawString(_font, new Vector2(bounds.Left + 78, bounds.Bottom - 206), Loc.GetString(symptom.Message), color);
        if (_system.ReducedEffects) return;
    }
}
