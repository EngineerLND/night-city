// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._NC.Vehicle.AV.Components;
using Content.Server._NC.Vehicle.AV.Systems;
using Content.Shared._NC.Medical.Wounds;
using Content.Shared._NC.Vehicle.AV.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._NC.Vehicle;

/// <summary>An AV that loses its lift falls, spins and crashes; hits on its cabin reach the fans.</summary>
[TestFixture]
public sealed class NCAVCrashTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Connected = false, Dirty = true };

    private MapId _map;
    private EntityUid _floor;

    private async Task<EntityUid> SpawnAv()
    {
        await Server.WaitAssertion(() =>
        {
            var maps = Server.System<SharedMapSystem>();
            maps.CreateMap(out _map);
            var floor = maps.CreateGridEntity(_map);
            _floor = floor;
            var plating = new Tile(Server.ResolveDependency<ITileDefinitionManager>()["Plating"].TileId);
            var tiles = new List<(Vector2i, Tile)>();
            for (var x = -20; x <= 40; x++)
            for (var y = -20; y <= 40; y++)
                tiles.Add((new Vector2i(x, y), plating));
            maps.SetTiles(floor, tiles);
            Server.System<SharedPhysicsSystem>().SetBodyType(_floor, BodyType.Static);
            SEntMan.SpawnEntity("NCAVTraumaTeam", new MapCoordinates(new Vector2(10, 10), _map));
        });
        await Server.WaitRunTicks(3);
        EntityUid av = default;
        await Server.WaitAssertion(() => av = SEntMan.EntityQuery<NCAVComponent>().Select(c => c.Owner).Single());
        return av;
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
    public async Task WithoutLiftItFallsFasterThanItCanDescendAndSpins()
    {
        var av = await SpawnAv();
        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<NCAVComponent>(av);
            var body = SEntMan.GetComponent<PhysicsComponent>(av);
            Server.System<NCAVSystem>().TakeOff((av, comp), body);
            comp.Height = 0.95f;
            foreach (var fan in Children<NCAVLifterComponent>(av))
                SEntMan.DeleteEntity(fan);
        });

        var fastest = 0f;
        var spin = 0f;
        var wasFalling = false;
        for (var i = 0; i < 90; i++)
        {
            await Server.WaitRunTicks(1);
            await Server.WaitAssertion(() =>
            {
                var comp = SEntMan.GetComponent<NCAVComponent>(av);
                fastest = MathF.Max(fastest, -comp.VerticalVelocity);
                spin = MathF.Max(spin, MathF.Abs(SEntMan.GetComponent<PhysicsComponent>(av).AngularVelocity));
                wasFalling |= comp.Falling;
            });
        }

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<NCAVComponent>(av);
            Assert.That(wasFalling, Is.True, "Without fans the AV is falling.");
            Assert.That(fastest, Is.GreaterThan(comp.MaxVerticalSpeed), "It falls faster than a controlled descent.");
            Assert.That(spin, Is.GreaterThan(0.1f), "A falling AV spins.");
            Assert.That(comp.Airborne, Is.False, "It comes down.");
            Assert.That(comp.Falling, Is.False);
        });
    }

    [Test]
    public async Task CrashHurtsThoseAboardAndUnder()
    {
        var av = await SpawnAv();
        EntityUid aboard = default;
        EntityUid under = default;
        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<NCAVComponent>(av);
            var body = SEntMan.GetComponent<PhysicsComponent>(av);
            Server.System<NCAVSystem>().TakeOff((av, comp), body);
            aboard = SEntMan.SpawnEntity("MobHuman", new EntityCoordinates(av, new Vector2(0.5f, 0.5f)));
            under = SEntMan.SpawnEntity("MobHuman", new EntityCoordinates(_floor, new Vector2(10, 11)));
            comp.Height = 0.05f;
            // Below the explosion threshold, above the crash one.
            comp.VerticalVelocity = -3f;
        });
        await Server.WaitRunTicks(30);
        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<NCAVComponent>(av);
            Assert.That(comp.Airborne, Is.False);
            Assert.That(SEntMan.GetComponent<TransformComponent>(aboard).GridUid, Is.EqualTo(av));
            Assert.That(SEntMan.GetComponent<NCWoundContainerComponent>(aboard).Wounds, Is.Not.Empty,
                "The crash throws those aboard about.");
            Assert.That(SEntMan.GetComponent<NCWoundContainerComponent>(under).Wounds, Is.Not.Empty,
                "Whoever it comes down on is hurt.");
        });
    }

    [Test]
    public async Task HitsOnTheCabinReachTheFans()
    {
        var av = await SpawnAv();
        await Server.WaitAssertion(() =>
        {
            var plating = Children<NCAVPlatingComponent>(av);
            Assert.That(plating, Is.Not.Empty, "The cabin's walls, windows and doors are plating.");

            var damageable = Server.System<DamageableSystem>();
            var fans = Children<NCAVLifterComponent>(av);
            var before = fans.Sum(f => damageable.GetTotalDamage(f).Float());
            var blunt = new DamageSpecifier(Server.ProtoMan.Index<DamageTypePrototype>(new ProtoId<DamageTypePrototype>("Blunt")), FixedPoint2.New(40));
            // Several hits, so the fuel tank's small share cannot swallow all of them.
            for (var i = 0; i < 6; i++)
                damageable.TryChangeDamage(plating[i % plating.Count], blunt, ignoreResistances: true);

            var after = Children<NCAVLifterComponent>(av).Sum(f => damageable.GetTotalDamage(f).Float());
            Assert.That(after, Is.GreaterThan(before), "Part of every hit goes through to a lift fan.");
        });
    }

    [Test]
    public async Task HardCrashExplodes()
    {
        var av = await SpawnAv();
        var plating = new List<EntityUid>();
        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<NCAVComponent>(av);
            var body = SEntMan.GetComponent<PhysicsComponent>(av);
            Server.System<NCAVSystem>().TakeOff((av, comp), body);
            plating.AddRange(Children<NCAVPlatingComponent>(av));
            comp.Height = 0.05f;
            comp.VerticalVelocity = -5f;
        });
        await Server.WaitRunTicks(120);
        await Server.WaitAssertion(() =>
        {
            var damageable = Server.System<DamageableSystem>();
            var wrecked = plating.Count(p => SEntMan.Deleted(p) || damageable.GetTotalDamage(p) > FixedPoint2.Zero);
            Assert.That(wrecked, Is.GreaterThan(0), "A crash this hard blows the wreck up.");
        });
    }
}
