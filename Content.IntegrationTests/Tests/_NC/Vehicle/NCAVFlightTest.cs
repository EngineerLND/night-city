// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._NC.Vehicle.AV.Systems;
using Content.Shared._NC.Vehicle.AV.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._NC.Vehicle;

[TestFixture]
public sealed class NCAVFlightTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Connected = false, Dirty = true };

    private MapId _map;
    private EntityUid _floor;
    private EntityUid? _bystander;

    /// <summary>A floor big enough for the AV, then a Trauma Team AV spawned over it.</summary>
    private async Task<EntityUid> SpawnAvOverFloor(Vector2 at, Vector2? bystander = null)
    {
        _bystander = null;
        EntityUid spawner = default;
        await Server.WaitAssertion(() =>
        {
            var maps = Server.System<SharedMapSystem>();
            maps.CreateMap(out _map);
            var floor = maps.CreateGridEntity(_map);
            var plating = new Tile(Server.ResolveDependency<ITileDefinitionManager>()["Plating"].TileId);
            var tiles = new List<(Vector2i, Tile)>();
            for (var x = -20; x <= 40; x++)
            for (var y = -20; y <= 40; y++)
                tiles.Add((new Vector2i(x, y), plating));
            maps.SetTiles(floor, tiles);
            // City floors are static; a dynamic grid would collide with the AV like another ship.
            Server.System<SharedPhysicsSystem>().SetBodyType(floor, Robust.Shared.Physics.BodyType.Static);
            _floor = floor;
            if (bystander is { } where)
                _bystander = SEntMan.SpawnEntity("MobHuman", new EntityCoordinates(_floor, where));
            spawner = SEntMan.SpawnEntity("NCAVTraumaTeam", new MapCoordinates(at, _map));
        });
        await Server.WaitRunTicks(3);
        EntityUid av = default;
        await Server.WaitAssertion(() =>
        {
            av = SEntMan.EntityQuery<NCAVComponent>().Select(c => c.Owner).Single();
        });
        return av;
    }

    [Test]
    public async Task AirborneAvCarriesItsMomentum()
    {
        var av = await SpawnAvOverFloor(new Vector2(10, 10));
        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<NCAVComponent>(av);
            var body = SEntMan.GetComponent<PhysicsComponent>(av);
            Server.System<NCAVSystem>().TakeOff((av, comp), body);
            comp.Height = 0.5f;
            Server.System<SharedPhysicsSystem>().SetLinearVelocity(av, new Vector2(0, 10), body: body);
        });
        await Server.WaitRunTicks(30);
        await Server.WaitAssertion(() =>
        {
            var speed = SEntMan.GetComponent<PhysicsComponent>(av).LinearVelocity.Length();
            Assert.That(speed, Is.GreaterThan(4f), "With the stick released an AV glides on instead of braking hard.");
            Assert.That(speed, Is.LessThan(10f), "Air drag and stabilisation still slow it down.");
        });
    }

    [Test]
    public async Task LandingCrushesWhatIsUnderTheHull()
    {
        // Someone already standing on the floor where the AV comes down.
        var av = await SpawnAvOverFloor(new Vector2(10, 10), new Vector2(10, 11));
        var person = _bystander!.Value;
        EntityUid table = default;
        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<NCAVComponent>(av);
            var body = SEntMan.GetComponent<PhysicsComponent>(av);
            Server.System<NCAVSystem>().TakeOff((av, comp), body);
            comp.Height = 0.05f;
            comp.VerticalVelocity = -1f;
            // Something low under the hull and someone standing there.
            table = SEntMan.SpawnEntity("Table", new EntityCoordinates(_floor, new Vector2(10.5f, 8.5f)));
        });
        await Server.WaitRunTicks(60);
        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<NCAVComponent>(av);
            Assert.That(comp.Airborne, Is.False, "Low things under it do not stop an AV from setting down.");
            Assert.That(SEntMan.Deleted(table) || SEntMan.IsQueuedForDeletion(table), Is.True, "The table is crushed.");

            var grid = SEntMan.GetComponent<MapGridComponent>(av);
            var xform = SEntMan.GetComponent<TransformComponent>(av);
            var transform = Server.System<SharedTransformSystem>();
            var local = Vector2.Transform(transform.GetWorldPosition(person), Matrix3x2Invert(transform.GetWorldMatrix(xform)));
            Assert.That(grid.LocalAABB.Contains(local), Is.False, "Whoever was under the hull is shoved out.");
        });
    }

    [Test]
    public async Task ClimbingStopsUnderAFloorAndDescendingNeedsOpenAir()
    {
        var av = await SpawnAvOverFloor(new Vector2(10, 10));
        await Server.WaitAssertion(() =>
        {
            var maps = Server.System<SharedMapSystem>();
            var zLevels = Server.System<Content.Server._NC.ZLevels.Core.NCZLevelsSystem>();
            maps.CreateMap(out var upperId);
            var network = zLevels.CreateMapNetwork();
            Assert.That(zLevels.TryAddMapsIntoNetwork(network, new Dictionary<EntityUid, int>
            {
                [maps.GetMap(_map)] = 0,
                [maps.GetMap(upperId)] = 1,
            }), Is.True);

            var system = Server.System<NCAVSystem>();
            var grid = (av, SEntMan.GetComponent<MapGridComponent>(av));
            Assert.That(system.CanEnterAdjacentLevel(grid, 1), Is.True, "Open sky above lets the AV climb.");
            Assert.That(system.CanEnterAdjacentLevel(grid, -1), Is.False, "There is no level below in this network.");

            // A floor on the level above over the AV is a ceiling.
            var roof = maps.CreateGridEntity(upperId);
            var plating = new Tile(Server.ResolveDependency<ITileDefinitionManager>()["Plating"].TileId);
            maps.SetTiles(roof, new List<(Vector2i, Tile)> { (new Vector2i(10, 10), plating) });
            Assert.That(system.CanEnterAdjacentLevel(grid, 1), Is.False, "The AV cannot climb through a floor above it.");
        });
    }

    private List<EntityUid> Children<T>(EntityUid av) where T : IComponent
    {
        var list = new List<EntityUid>();
        var children = SEntMan.GetComponent<TransformComponent>(av).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (SEntMan.HasComponent<T>(child))
                list.Add(child);
        }

        return list;
    }

    [Test]
    public async Task DamagedFansLiftLessAndADryTankLiftsNothing()
    {
        var av = await SpawnAvOverFloor(new Vector2(10, 10));
        float fullLift = 0;
        await Server.WaitRunTicks(70);
        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<NCAVComponent>(av);
            fullLift = comp.AvailableLift;
            Assert.That(fullLift, Is.GreaterThan(0f));
            Assert.That(comp.Fuel, Is.EqualTo(1f).Within(0.01f), "The AV starts with a full tank.");
            Assert.That(comp.FansTotal, Is.EqualTo(2));

            var fan = Children<Content.Server._NC.Vehicle.AV.Components.NCAVLifterComponent>(av).First();
            var structural = new Content.Shared.Damage.DamageSpecifier(
                Server.ProtoMan.Index<Content.Shared.Damage.Prototypes.DamageTypePrototype>(new ProtoId<Content.Shared.Damage.Prototypes.DamageTypePrototype>("Structural")),
                Content.Shared.FixedPoint.FixedPoint2.New(100));
            Server.System<Content.Shared.Damage.Systems.DamageableSystem>().TryChangeDamage(fan, structural, ignoreResistances: true);
        });
        await Server.WaitRunTicks(70);
        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<NCAVComponent>(av);
            Assert.That(comp.AvailableLift, Is.EqualTo(fullLift * 0.75f).Within(fullLift * 0.02f),
                "A fan at half condition gives half its lift.");

            var tank = Children<Content.Server._NC.Vehicle.AV.Components.NCAVFuelTankComponent>(av).Single();
            var solutions = Server.System<Content.Shared.Chemistry.EntitySystems.SharedSolutionContainerSystem>();
            Assert.That(solutions.TryGetSolution(tank, "tank", out var soln, out _), Is.True);
            solutions.RemoveAllSolution(soln!.Value);
        });
        await Server.WaitRunTicks(70);
        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<NCAVComponent>(av);
            Assert.That(comp.Fuel, Is.EqualTo(0f).Within(0.001f));
            Assert.That(comp.AvailableLift, Is.EqualTo(0f), "Without fuel the fans give no lift.");
        });
    }

    [Test]
    public async Task HardLandingDamagesTheFans()
    {
        var av = await SpawnAvOverFloor(new Vector2(10, 10));
        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<NCAVComponent>(av);
            var body = SEntMan.GetComponent<PhysicsComponent>(av);
            Server.System<NCAVSystem>().TakeOff((av, comp), body);
            comp.Height = 0.02f;
            comp.VerticalVelocity = -comp.MaxVerticalSpeed;
        });
        await Server.WaitRunTicks(30);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.GetComponent<NCAVComponent>(av).Airborne, Is.False);
            var damageable = Server.System<Content.Shared.Damage.Systems.DamageableSystem>();
            foreach (var fan in Children<Content.Server._NC.Vehicle.AV.Components.NCAVLifterComponent>(av))
                Assert.That(damageable.GetTotalDamage(fan).Float(), Is.GreaterThan(10f), "Slamming down hurts the fans.");
        });
    }

    private static Matrix3x2 Matrix3x2Invert(Matrix3x2 matrix)
    {
        Matrix3x2.Invert(matrix, out var inverse);
        return inverse;
    }
}
