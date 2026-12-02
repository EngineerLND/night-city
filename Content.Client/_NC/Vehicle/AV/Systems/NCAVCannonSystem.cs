// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using Content.Client._NC.ZLevels.Core;
using Content.Shared._NC.Vehicle.AV.Components;
using Content.Shared._NC.Vehicle.AV.Systems;

namespace Content.Client._NC.Vehicle.AV.Systems;

/// <summary>
/// Client side of the AV cannon: predicted shots are cancelled; the server fires. The gunner's view follows the level
/// the controls aim at, so aiming down or up shows that level straight under the cursor.
/// </summary>
public sealed partial class NCAVCannonSystem : SharedNCAVCannonSystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<NCAVGunnerViewComponent, NCGetZLevelViewShiftEvent>(OnViewShift);
    }

    private void OnViewShift(Entity<NCAVGunnerViewComponent> ent, ref NCGetZLevelViewShiftEvent args)
    {
        if (TryComp<NCAVCannonControlsComponent>(ent.Comp.Controls, out var controls))
            args.Shift = Math.Clamp(controls.Level, -1, 1);
    }
}
