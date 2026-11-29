// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using System.Linq;
using Content.Shared._NC.Fixers;
using Content.Shared.Hands;

namespace Content.Server._NC.Fixers;

/// <summary>
/// Mission props: prisoners, evidence, loot and machinery a job places at the prop markers of its objective's
/// building. Side objectives on them pay the crew through <see cref="NCMissionBonusSystem"/>; loot that somebody
/// picks up becomes theirs and is no longer cleared away with the job.
/// </summary>
public sealed partial class NCFixerMissionSystem
{
    private void InitializeProps()
    {
        SubscribeLocalEvent<NCMissionLootComponent, GotEquippedHandEvent>(OnLootPickedUp,
            after: [typeof(NCMissionGuardSystem)]);
    }

    private void SpawnProps(ActiveMission active, NCFixerMissionPrototype mission)
    {
        if (mission.Props.Count == 0 || active.Objective is not { } objective)
            return;

        var markers = new List<EntityUid>();
        var query = EntityQueryEnumerator<NCMissionMarkerComponent>();
        while (query.MoveNext(out var uid, out var marker))
        {
            if (marker.Kind == NCMissionMarkerKind.Prop &&
                (mission.Owner == null || marker.Owner == mission.Owner) &&
                _guards.IsNearby(objective, uid))
            {
                markers.Add(uid);
            }
        }

        _random.Shuffle(markers);
        var next = 0;
        foreach (var prop in mission.Props)
        {
            for (var i = 0; i < Math.Max(1, prop.Count); i++)
            {
                var coordinates = markers.Count > 0
                    ? Transform(markers[next++ % markers.Count]).Coordinates
                    : Transform(objective).Coordinates.Offset(new System.Numerics.Vector2(
                        _random.NextFloat(-2f, 2f), _random.NextFloat(-2f, 2f)));
                var spawned = SpawnMissionEntity(active, prop.Spawn, coordinates);
                if (TryComp<NCMissionBonusComponent>(spawned, out var bonus))
                {
                    bonus.Leader = active.ProfileId;
                    bonus.Crew = Profiles(active).ToList();
                    bonus.Fixer = mission.DropFixer ?? mission.Fixer;
                    bonus.Origin = _transform.GetMapCoordinates(spawned);
                }
            }
        }
    }

    /// <summary>A member who joins late shares the side objectives too.</summary>
    private void ShareBonuses(ActiveMission active, int profileId)
    {
        foreach (var uid in active.Spawned)
        {
            if (TryComp<NCMissionBonusComponent>(uid, out var bonus) && !bonus.Crew.Contains(profileId))
                bonus.Crew.Add(profileId);
        }
    }

    /// <summary>Picked-up loot leaves the job: it is no longer a mission entity that gets cleared or forgotten.</summary>
    private void OnLootPickedUp(Entity<NCMissionLootComponent> ent, ref GotEquippedHandEvent args)
    {
        if (ent.Comp.Taken)
            return;

        ent.Comp.Taken = true;
        RemCompDeferred<NCMissionEntityComponent>(ent);
    }
}
