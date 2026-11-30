// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Robust.Client.Graphics;

namespace Content.Client._NC.Medical.Pharmacology;

/// <summary>
/// Keeps the compound vision overlay on screen. The overlay draws nothing until the local player's compounds give it
/// something to show, so it can stay registered for the whole session.
/// </summary>
public sealed partial class NCDrugVisionSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlays = default!;

    private NCDrugVisionOverlay? _overlay;

    public override void Initialize()
    {
        base.Initialize();
        _overlay = new NCDrugVisionOverlay();
        _overlays.AddOverlay(_overlay);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        if (_overlay != null)
            _overlays.RemoveOverlay(_overlay);
        _overlay = null;
    }
}
