// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Content.Shared._NC.Vehicle.AV.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Shuttles.Components;

namespace Content.Server._NC.Vehicle.AV.Systems;

/// <summary>
/// The pilot sees the AV nose up. A player who steps aboard keeps the view they had, turned to the nearest right
/// angle of the hull, so an AV parked sideways would be flown sideways for good: the stick pushes the nose, and
/// the nose points across the screen. Taking the pilot console turns the view so the nose points up; from then on
/// the view turns with the AV as it always does on a grid.
/// </summary>
public sealed partial class NCAVSystem
{
    /// <summary>Pilots whose view has been turned nose up since they took the console.</summary>
    private readonly HashSet<EntityUid> _alignedPilots = [];

    private readonly HashSet<EntityUid> _seatedPilots = [];

    private void UpdatePilotViews()
    {
        _seatedPilots.Clear();
        var pilots = EntityQueryEnumerator<PilotComponent, InputMoverComponent>();
        while (pilots.MoveNext(out var uid, out var pilot, out var mover))
        {
            if (pilot.Console is not { } console ||
                Transform(console).GridUid is not { } grid ||
                !HasComp<NCAVComponent>(grid))
            {
                continue;
            }

            _seatedPilots.Add(uid);
            // Wait until the pilot's view is tied to the AV itself; boarding switches it over a moment later.
            if (_alignedPilots.Contains(uid) || mover.RelativeEntity != grid)
                continue;

            // The console faces the nose: turn the view so the console's forward points up the screen.
            mover.TargetRelativeRotation = Transform(console).LocalRotation;
            Dirty(uid, mover);
            _alignedPilots.Add(uid);
        }

        // Whoever left the console is turned again the next time they take it.
        _alignedPilots.IntersectWith(_seatedPilots);
    }
}
