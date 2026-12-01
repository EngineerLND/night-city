// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._NC.Vehicle;
using Content.Shared._NC.Vehicle;
using Content.Shared._NC.Vehicle.Components;
using Content.Shared._NC.Vehicle.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._NC.Vehicle;

public sealed partial class NCVehicleLifecycleTest
{
    [Test]
    [RunOnSide(Side.Server)]
    public void EveryChassisHasADriverSeat()
    {
        // A child seat map replaces its parent's, so a chassis that only lists rear seats loses the driver.
        var prototypes = Server.ResolveDependency<IPrototypeManager>();
        foreach (var chassis in prototypes.EnumeratePrototypes<NCVehicleChassisPrototype>())
        {
            Assert.That(chassis.Seats.Values.Count(seat => seat.Driver), Is.EqualTo(1),
                $"{chassis.ID} must have exactly one driver seat.");
        }
    }

    /// <summary>
    /// Every passenger seat shares one name, and verbs are told apart by it, so the menu shows one passenger verb;
    /// it must keep seating people until every passenger seat is taken.
    /// </summary>
    [TestCase("NCVehicleNcpdResponse2045")]
    [TestCase("NCVehicleNcpdPatrol2045")]
    [TestCase("NCVehicleThortonGalena2045")]
    [TestCase("NCVehicleThortonColby2045")]
    [TestCase("NCVehicleVillefortAlvarado2045")]
    [RunOnSide(Side.Server)]
    public void PassengerVerbFillsEveryPassengerSeat(string prototype)
    {
        Server.System<SharedMapSystem>().CreateMap(out var map);
        var car = SEntMan.SpawnEntity(prototype, new MapCoordinates(Vector2.Zero, map));
        if (SEntMan.TryGetComponent<Content.Shared.Lock.LockComponent>(car, out var carLock) && carLock.Locked)
            Server.System<Content.Shared.Lock.LockSystem>().Unlock(car, null, carLock);
        var verbs = Server.System<Content.Shared.Verbs.SharedVerbSystem>();
        var containers = Server.System<SharedContainerSystem>();
        var seated = new HashSet<string>();
        var people = new List<EntityUid>();
        for (var i = 0; i < 3; i++)
        {
            var person = SEntMan.SpawnEntity("MobHuman", new MapCoordinates(new Vector2(1f, 0), map));
            SEntMan.AddComponent<Robust.Shared.Player.ActorComponent>(person);
            people.Add(person);
            var passenger = verbs.GetLocalVerbs(car, person, typeof(Content.Shared.Verbs.AlternativeVerb))
                .Where(verb => verb.TextLocalizationId == "nc-vehicle-seat-passenger")
                .ToList();
            Assert.That(passenger, Has.Count.EqualTo(1), "One passenger verb for every passenger seat.");
            passenger[0].Act!();
            Assert.That(SEntMan.TryGetComponent<NCVehicleOccupantComponent>(person, out var link), Is.True,
                $"Passenger {i + 1} finds a free seat.");
            Assert.That(seated.Add(link!.Seat), Is.True, "Each passenger takes a different seat.");
            Assert.That(containers.TryGetContainer(car, "nc-vehicle-" + link.Seat, out var seat) && seat!.Contains(person));
        }

        Assert.That(seated, Does.Contain("passenger"), "The front passenger seat fills first.");
        // Session-less actors must not outlive the test.
        foreach (var person in people)
            SEntMan.RemoveComponent<Robust.Shared.Player.ActorComponent>(person);
    }

    [Test]
    public async Task OutsiderPullsAnOccupantOutPastTheirOwnBody()
    {
        EntityUid car = default;
        EntityUid occupant = default;
        await Server.WaitAssertion(() =>
        {
            Server.System<SharedMapSystem>().CreateMap(out var map);
            car = SEntMan.SpawnEntity("NCToyotaSupra1996", new MapCoordinates(Vector2.Zero, map));
            occupant = SEntMan.SpawnEntity("MobHuman", new MapCoordinates(Vector2.Zero, map));
            // The puller stands right where the passenger door lets people out.
            var puller = SEntMan.SpawnEntity("MobHuman", new MapCoordinates(new Vector2(1.15f, 0), map));
            var containers = Server.System<SharedContainerSystem>();
            Assert.That(containers.TryGetContainer(car, "nc-vehicle-passenger", out var seat), Is.True);
            Assert.That(containers.Insert(occupant, seat!), Is.True);
            var link = SEntMan.EnsureComponent<NCVehicleOccupantComponent>(occupant);
            link.Vehicle = car;
            link.Seat = "passenger";

            var occupants = Server.System<NCVehicleOccupantSystem>();
            Assert.That(occupants.CanPullOut(car, puller, occupant), Is.True);
            Assert.That(occupants.TryPullOut(car, puller, occupant), Is.True,
                "A seated body sits in a container; the pull must not need the do-after to reach it.");
        });
        await Server.WaitRunTicks(240);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Server.System<SharedContainerSystem>().IsEntityInContainer(occupant), Is.False);
            Assert.That(SEntMan.HasComponent<NCVehicleOccupantComponent>(occupant), Is.False);
        });
    }

    [TestCase("NCVehicleNcpdPatrol2045")]
    [TestCase("NCVehicleNcpdResponse2045")]
    [RunOnSide(Side.Server)]
    public void PoliceDriversSwitchTheSirenAndKeepTheirEngineSounds(string prototype)
    {
        Server.System<SharedMapSystem>().CreateMap(out var map);
        var car = SEntMan.SpawnEntity(prototype, new MapCoordinates(Vector2.Zero, map));
        var driver = SEntMan.SpawnEntity("MobHuman", new MapCoordinates(Vector2.Zero, map));
        SEntMan.GetComponent<NCVehicleDriveComponent>(car).Driver = driver;

        var accessories = SEntMan.GetComponent<NCVehicleAccessoriesComponent>(car);
        Assert.That(accessories.StartupSound, Is.Not.Null, "Overriding the horn must keep the inherited engine sounds.");
        Assert.That(accessories.HornSound, Is.InstanceOf<SoundPathSpecifier>());
        Assert.That(((SoundPathSpecifier) accessories.HornSound!).Path.ToString(), Does.Contain("ncpd_quack"));

        var system = Server.System<NCVehicleAccessorySystem>();
        var siren = SEntMan.GetComponent<NCVehicleSirenComponent>(car);
        Assert.That(system.TryUse(car, driver, NCVehicleDriverAction.Siren), Is.True);
        Assert.That(siren.Active, Is.True);
        Assert.That(system.TryUse(car, driver, NCVehicleDriverAction.Siren), Is.True);
        Assert.That(siren.Active, Is.False);

        var civilian = SEntMan.SpawnEntity("NCToyotaSupra1996", new MapCoordinates(new Vector2(5, 0), map));
        SEntMan.GetComponent<NCVehicleDriveComponent>(civilian).Driver = driver;
        Assert.That(system.TryUse(civilian, driver, NCVehicleDriverAction.Siren), Is.False);
    }
}
