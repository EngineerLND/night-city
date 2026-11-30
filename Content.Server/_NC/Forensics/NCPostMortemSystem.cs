// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using System.Linq;
using Content.Shared._NC.Medical.Wounds;
using Content.Shared.Mobs;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._NC.Forensics;

/// <summary>When a body died, for the forensic scanner to estimate the time of death.</summary>
[RegisterComponent]
public sealed partial class NCTimeOfDeathComponent : Component
{
    [ViewVariables]
    public TimeSpan DiedAt;
}

/// <summary>
/// A forensic scanner over a body reads it like a coroner would: whether it is alive, roughly how long it has been
/// dead, and its wounds grouped by kind, with how many shots went in and how many came out and where. Enough to say
/// how someone died and when, not who did it.
/// </summary>
public sealed partial class NCPostMortemSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<NCWoundContainerComponent, NCForensicFindingsEvent>(OnBodyScanned);
    }

    private void OnMobStateChanged(MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Dead)
            EnsureComp<NCTimeOfDeathComponent>(args.Target).DiedAt = _timing.CurTime;
        else if (args.OldMobState == MobState.Dead)
            RemComp<NCTimeOfDeathComponent>(args.Target);
    }

    private void OnBodyScanned(Entity<NCWoundContainerComponent> ent, ref NCForensicFindingsEvent args)
    {
        var now = _timing.CurTime;
        if (TryComp<NCTimeOfDeathComponent>(ent, out var death))
        {
            args.Lines.Add(Loc.GetString("nc-postmortem-dead", ("minutes", Minutes(now - death.DiedAt))));
        }

        var wounds = ent.Comp.Wounds.Values.ToList();
        if (wounds.Count == 0)
        {
            args.Lines.Add(Loc.GetString("nc-postmortem-no-wounds"));
            return;
        }

        foreach (var group in wounds.GroupBy(wound => wound.WoundType).OrderByDescending(group => group.Count()))
        {
            var exits = group.Count(wound => wound.IsExitWound);
            var entries = group.Count() - exits;
            var zones = string.Join(", ", group
                .Select(wound => _prototypes.TryIndex(wound.TargetZone, out var zone)
                    ? Loc.GetString(zone.DisplayName)
                    : wound.TargetZone.Id)
                .Distinct());
            var kind = Loc.GetString($"nc-postmortem-kind-{group.Key.ToString().ToLowerInvariant()}");
            args.Lines.Add(group.Key == NCWoundType.Ballistic
                ? Loc.GetString("nc-postmortem-ballistic", ("entries", entries), ("exits", exits),
                    ("kept", Math.Max(0, entries - exits)), ("zones", zones))
                : Loc.GetString("nc-postmortem-wounds", ("kind", kind), ("count", group.Count()), ("zones", zones)));
        }

        var latest = wounds.Max(wound => wound.CreatedAt);
        args.Lines.Add(Loc.GetString("nc-postmortem-latest", ("minutes", Minutes(now - latest))));
    }

    private static int Minutes(TimeSpan span) => Math.Max(0, (int) Math.Round(span.TotalMinutes));
}
