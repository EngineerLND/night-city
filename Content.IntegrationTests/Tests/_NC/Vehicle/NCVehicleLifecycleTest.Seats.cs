// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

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
