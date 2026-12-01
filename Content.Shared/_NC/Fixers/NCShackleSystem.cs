// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Content.Shared.Examine;
using Content.Shared.Pulling.Events;

namespace Content.Shared._NC.Fixers;

/// <summary>A chained prisoner cannot be dragged off until the shackles are opened with the key.</summary>
public sealed partial class NCShackleSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<NCShackledComponent, BeingPulledAttemptEvent>(OnPullAttempt);
        SubscribeLocalEvent<NCShackledComponent, ExaminedEvent>(OnExamined);
    }

    private void OnPullAttempt(Entity<NCShackledComponent> ent, ref BeingPulledAttemptEvent args)
    {
        args.Cancel();
    }

    private void OnExamined(Entity<NCShackledComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("nc-mission-shackled"));
    }
}
