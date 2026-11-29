// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._NC.Vehicle.AV.Systems;
using Content.Shared._NC.Vehicle.AV.Components;
using Content.Shared.Doors.Components;
using Content.Shared.Hands.EntitySystems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.IntegrationTests.Tests._NC.Vehicle;

[TestFixture]
public sealed class NCAVSpawnTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Connected = false, Dirty = true };

    [TestCase("NCAVTraumaTeam", "TraumaTeamOperativeIDCard")]
    [TestCase("NCAVMilitech", "MilitechOperativeIDCard")]
    [TestCase("NCAVCivilian", null)]
    public async Task SpawnerPutsAReadyAvWithShuttersForItsCrew(string spawner, string? card)
    {
        EntityUid spawnerUid = default;
        MapId map = default;
        await Server.WaitAssertion(() =>
        {
            Server.System<SharedMapSystem>().CreateMap(out map);
            spawnerUid = SEntMan.SpawnEntity(spawner, new MapCoordinates(new Vector2(20, 20), map));
        });
        await Server.WaitRunTicks(3);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(spawnerUid) || SEntMan.IsQueuedForDeletion(spawnerUid), Is.True);
            var hulls = SEntMan.EntityQuery<NCAVHullComponent>().Select(h => h.Owner).ToList();
            Assert.That(hulls, Has.Count.EqualTo(1));
            var hull = hulls[0];
            var grid = SEntMan.GetComponent<TransformComponent>(hull).GridUid;
            Assert.That(grid, Is.Not.Null);
            Assert.That(SEntMan.HasComponent<NCAVComponent>(grid!.Value), Is.True);
            Assert.That(SEntMan.HasComponent<MapGridComponent>(grid.Value), Is.True);
            var world = Server.System<SharedTransformSystem>().GetWorldPosition(hull);
            Assert.That((world - new Vector2(20, 20)).Length(), Is.LessThan(0.1f), "The AV is centred on its spawner.");

            var shutters = SEntMan.EntityQuery<NCAVShutterComponent>()
                .Select(s => s.Owner)
                .Where(s => SEntMan.GetComponent<TransformComponent>(s).GridUid == grid)
                .ToList();
            Assert.That(shutters, Has.Count.EqualTo(4));

            var hullSystem = Server.System<NCAVHullSystem>();
            var stranger = SEntMan.SpawnEntity("MobHuman", new MapCoordinates(new Vector2(17, 20), map));
            var hullEnt = (hull, SEntMan.GetComponent<NCAVHullComponent>(hull));
            if (card == null)
            {
                Assert.That(hullSystem.TryToggleShutters(hullEnt, stranger), Is.True, "A civilian AV opens for anyone.");
                return;
            }

            Assert.That(hullSystem.TryToggleShutters(hullEnt, stranger), Is.False, "Strangers cannot open the shutters.");
            var crew = SEntMan.SpawnEntity("MobHuman", new MapCoordinates(new Vector2(17, 20), map));
            var id = SEntMan.SpawnEntity(card, new MapCoordinates(new Vector2(17, 20), map));
            Assert.That(Server.System<SharedHandsSystem>().TryPickupAnyHand(crew, id), Is.True);
            Assert.That(hullSystem.TryToggleShutters(hullEnt, crew), Is.True);
        });
        await Server.WaitRunTicks(90);
        await Server.WaitAssertion(() =>
        {
            var states = SEntMan.EntityQuery<NCAVShutterComponent>()
                .Select(s => SEntMan.GetComponent<DoorComponent>(s.Owner).State)
                .ToList();
            Assert.That(states, Is.All.EqualTo(DoorState.Open), "All shutters open together.");
        });
    }
}
