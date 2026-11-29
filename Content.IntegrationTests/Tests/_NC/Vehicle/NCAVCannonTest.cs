// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._NC.Vehicle.AV.Components;
using Content.Server._NC.Vehicle.AV.Systems;
using Content.Server._NC.ZLevels.Core;
using Content.Shared._NC.Vehicle.AV.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Hands.EntitySystems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Systems;

namespace Content.IntegrationTests.Tests._NC.Vehicle;

[TestFixture]
public sealed class NCAVCannonTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Connected = false, Dirty = true };

    private MapId _map;
    private MapId _below;
    private EntityUid _floor;

    /// <summary>A Militech AV over a floor that ends a few tiles past its nose; open air beyond, a level below.</summary>
    private async Task<EntityUid> SpawnMilitechAv()
    {
        await Server.WaitAssertion(() =>
        {
            var maps = Server.System<SharedMapSystem>();
            maps.CreateMap(out _map);
            maps.CreateMap(out _below);
            var zLevels = Server.System<NCZLevelsSystem>();
            Assert.That(zLevels.TryAddMapsIntoNetwork(zLevels.CreateMapNetwork(), new Dictionary<EntityUid, int>
            {
                [maps.GetMap(_below)] = -1,
                [maps.GetMap(_map)] = 0,
            }), Is.True);

            var plating = new Tile(Server.ResolveDependency<ITileDefinitionManager>()["Plating"].TileId);
            foreach (var (map, y0, y1) in new[] { (_map, -10, 20), (_below, -10, 40) })
            {
                var grid = maps.CreateGridEntity(map);
                var tiles = new List<(Vector2i, Tile)>();
                for (var x = -10; x <= 30; x++)
                for (var y = y0; y <= y1; y++)
                    tiles.Add((new Vector2i(x, y), plating));
                maps.SetTiles(grid, tiles);
                Server.System<SharedPhysicsSystem>().SetBodyType(grid, BodyType.Static);
                if (map == _map)
                    _floor = grid;
            }

            SEntMan.SpawnEntity("NCAVMilitech", new MapCoordinates(new Vector2(10, 5), _map));
        });
        await Server.WaitRunTicks(3);
        EntityUid console = default;
        await Server.WaitAssertion(() =>
        {
            console = SEntMan.EntityQuery<NCAVCannonComponent>().Select(c => c.Owner).Single();
        });
        return console;
    }

    [Test]
    public async Task OnlyTheCrewTakesTheCannonControls()
    {
        var console = await SpawnMilitechAv();
        await Server.WaitAssertion(() =>
        {
            var cannons = Server.System<NCAVCannonSystem>();
            var cannon = (console, SEntMan.GetComponent<NCAVCannonComponent>(console));
            var stranger = SEntMan.SpawnEntity("MobHuman", new MapCoordinates(new Vector2(30, 0), _map));
            Assert.That(cannons.TryTakeControls(cannon, stranger), Is.False);

            var gunner = SEntMan.SpawnEntity("MobHuman", new MapCoordinates(new Vector2(30, 0), _map));
            var id = SEntMan.SpawnEntity("MilitechOperativeIDCard", new MapCoordinates(new Vector2(30, 0), _map));
            Assert.That(Server.System<SharedHandsSystem>().TryPickupAnyHand(gunner, id), Is.True);
            Assert.That(cannons.TryTakeControls(cannon, gunner), Is.True);
            Assert.That(Server.System<SharedHandsSystem>().EnumerateHeld(gunner)
                .Any(SEntMan.HasComponent<NCAVCannonControlsComponent>), Is.True);
        });
    }

    [Test]
    public async Task ShellsBurstOnTheLineOrOnTheLevelBelow()
    {
        var console = await SpawnMilitechAv();
        EntityUid onLevel = default;
        EntityUid below = default;
        await Server.WaitAssertion(() =>
        {
            // A table in the line of fire ahead of the nose, and another on the level below under open air.
            onLevel = SEntMan.SpawnEntity("Table", new EntityCoordinates(_floor, new Vector2(10.5f, 17.5f)));
            below = SEntMan.SpawnEntity("Table", new MapCoordinates(new Vector2(10.5f, 30.5f), _below));
            var cannons = Server.System<NCAVCannonSystem>();
            var cannon = (console, SEntMan.GetComponent<NCAVCannonComponent>(console));
            Assert.That(cannons.TryFire(cannon, null, new MapCoordinates(new Vector2(10.5f, 17.5f), _map), false), Is.True);
            Assert.That(cannons.TryFire(cannon, null, new MapCoordinates(new Vector2(10.5f, 30.5f), _map), true), Is.True);
            Assert.That(cannon.Item2.Ammo, Is.EqualTo(cannon.Item2.MaxAmmo - 2));
        });
        await Server.WaitRunTicks(120);
        await Server.WaitAssertion(() =>
        {
            var damage = Server.System<DamageableSystem>();
            Assert.That(SEntMan.Deleted(onLevel) || damage.GetTotalDamage(onLevel).Float() > 0f, Is.True,
                "The shell bursts on the table in its path.");
            Assert.That(SEntMan.Deleted(below) || damage.GetTotalDamage(below).Float() > 0f, Is.True,
                "Sent down through open air, the shell bursts on the level below.");
        });
    }
}
