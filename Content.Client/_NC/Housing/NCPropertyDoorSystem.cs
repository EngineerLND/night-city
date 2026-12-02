// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Content.Shared._NC.Housing;
using Content.Shared.Doors;

namespace Content.Client._NC.Housing;

/// <summary>
/// The client cannot tell who holds a property's key or stands inside it, so it never predicts a locked property
/// door opening: the server decides, and the door opens when its state arrives. Predicting it would play the opening,
/// let the player step in and then snap both back when the server refuses.
/// </summary>
public sealed class NCPropertyDoorSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<NCPropertyDoorComponent, BeforeDoorOpenedEvent>(OnBeforeDoorOpened);
    }

    private void OnBeforeDoorOpened(Entity<NCPropertyDoorComponent> ent, ref BeforeDoorOpenedEvent args)
    {
        if (ent.Comp.Locked && !ent.Comp.Broken)
            args.Cancel();
    }
}
