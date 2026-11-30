// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._NC.City.Map;
using Content.Server._NC.Forensics;
using Content.Server._NC.ZLevels.Core;
using Content.Shared._NC.City.Map;
using Content.Shared._NC.Coordinates.Systems;
using Content.Shared._NC.Forensics;
using Content.Shared._NC.Medical.Wounds;
using Content.Shared.Forensics.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._NC.Forensics;

/// <summary>
/// The NCPD investigation kit: a fired cartridge carries the gun's serial, the records lookup turns a serial or a
/// fingerprint into a name, evidence bags seal and break, GPS trackers hide on a person and report to the police
/// console until swept, and a forensic scan of a body tells how long it has been dead and what killed it.
/// </summary>
[TestFixture]
[TestOf(typeof(NCBallisticsSystem))]
[NonParallelizable]
public sealed class NCForensicsTest : GameTest
{
    public override PoolSettings PoolSettings => new()
    {
        Connected = false,
        Dirty = true,
    };

    [Test]
    public async Task InvestigationKitWorks()
    {
        var map = await Pair.CreateTestMap();
        EntityUid shooter = default, target = default, gun = default, scanner = default;
        await Server.WaitPost(() =>
        {
            var maps = Server.System<SharedMapSystem>();
            var plating = Server.ResolveDependency<ITileDefinitionManager>()["Plating"].TileId;
            for (var x = -4; x <= 12; x++)
            {
                for (var y = -4; y <= 4; y++)
                    maps.SetTile(map.Grid, new Vector2i(x, y), new Tile(plating));
            }

            var zLevels = Server.System<NCZLevelsSystem>();
            var network = zLevels.CreateMapNetwork();
            Assert.That(zLevels.TryAddMapsIntoNetwork(network, new Dictionary<EntityUid, int> { [map.MapUid] = 0 }), Is.True);

            var origin = new EntityCoordinates(map.Grid, new Vector2(0.5f, 0.5f));
            shooter = SEntMan.SpawnEntity("MobHuman", origin);
            target = SEntMan.SpawnEntity("MobHuman", origin.Offset(new Vector2(6, 0)));
            gun = SEntMan.SpawnEntity("WeaponPistolViper", origin);
            scanner = SEntMan.SpawnEntity("ForensicScanner", origin);
            Assert.That(Server.System<SharedHandsSystem>().TryPickupAnyHand(shooter, gun), Is.True);
            var guns = Server.System<SharedGunSystem>();
            guns.UseChambered(gun, SEntMan.GetComponent<ChamberMagazineAmmoProviderComponent>(gun), shooter);
            Assert.That(guns.GetChamberEntity(gun), Is.Not.Null);

            var ballistics = Server.System<NCBallisticsSystem>();
            Assert.That(ballistics.TryRegister(gun, "Test Holder", "Gun store"), Is.True);
        });

        // Picking a gun up puts it on a short cooldown.
        await Pair.RunTicksSync(60);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Server.System<SharedGunSystem>().AttemptShoot(shooter, (gun, SEntMan.GetComponent<GunComponent>(gun)),
                SEntMan.GetComponent<TransformComponent>(target).Coordinates, target), Is.True);
        });

        await Pair.RunTicksSync(30);

        await Server.WaitAssertion(() =>
        {
            var loc = Server.ResolveDependency<ILocalizationManager>();
            var ballistics = Server.System<NCBallisticsSystem>();
            var lookup = Server.System<NCForensicLookupSystem>();
            var serial = SEntMan.GetComponent<NCWeaponSerialComponent>(gun).Serial;

            // The fired cartridge carries the gun's firing pin mark.
            var casings = new List<EntityUid>();
            var query = SEntMan.EntityQueryEnumerator<NCSpentCasingComponent>();
            while (query.MoveNext(out var uid, out var spent))
            {
                Assert.That(spent.Serial, Is.EqualTo(serial));
                casings.Add(uid);
            }

            Assert.That(casings, Is.Not.Empty, "a fired cartridge should leave a stamped casing");
            var casing = casings[0];

            // A scanner that read the casing recognises the gun.
            var casingScan = new NCForensicFindingsEvent(scanner, shooter);
            SEntMan.EventBus.RaiseLocalEvent(casing, casingScan);
            Assert.That(casingScan.Lines, Is.Not.Empty);
            var gunScan = new NCForensicFindingsEvent(scanner, shooter);
            SEntMan.EventBus.RaiseLocalEvent(gun, gunScan);
            Assert.That(gunScan.Lines, Does.Contain(loc.GetString("nc-ballistics-match")));

            // The records lookup turns the serial, in any spelling, and a fingerprint into names.
            Assert.That(ballistics.TryFindBySerial(serial.Replace("-", " ").ToLowerInvariant(), out _), Is.True);
            Assert.That(lookup.TryLookup(serial, out var kind, out var name, out _), Is.True);
            Assert.That(kind, Is.EqualTo(NCForensicMatchKind.WeaponRegistered));
            Assert.That(name, Is.EqualTo("Test Holder"));
            var fingerprint = SEntMan.GetComponent<FingerprintComponent>(shooter).Fingerprint;
            Assert.That(fingerprint, Is.Not.Null);
            Assert.That(lookup.TryLookup(fingerprint!, out kind, out name, out _), Is.True);
            Assert.That(kind, Is.EqualTo(NCForensicMatchKind.Fingerprint));
            Assert.That(name, Is.EqualTo(SEntMan.GetComponent<MetaDataComponent>(shooter).EntityName));

            // The evidence bag seals on the first item and the seal breaks when it comes out.
            var containers = Server.System<SharedContainerSystem>();
            var bag = SEntMan.SpawnEntity("NCEvidenceBag", SEntMan.GetComponent<TransformComponent>(shooter).Coordinates);
            var storage = containers.GetContainer(bag, "storagebase");
            Assert.That(containers.Insert(casing, storage), Is.True);
            var bagState = SEntMan.GetComponent<NCEvidenceBagComponent>(bag);
            Assert.That(bagState.State, Is.EqualTo(NCEvidenceSealState.Sealed));
            Assert.That(bagState.Contents, Is.EqualTo(SEntMan.GetComponent<MetaDataComponent>(casing).EntityName));
            Assert.That(containers.Remove(casing, storage), Is.True);
            Assert.That(bagState.State, Is.EqualTo(NCEvidenceSealState.Broken));
            Assert.That(containers.Insert(casing, storage), Is.True);
            Assert.That(bagState.State, Is.EqualTo(NCEvidenceSealState.Broken), "a broken seal stays broken");

            // A police tracker hides on the target and shows on the police console until swept.
            var trackers = Server.System<NCGpsTrackerSystem>();
            var tracker = SEntMan.SpawnEntity("NCGpsTrackerPolice", SEntMan.GetComponent<TransformComponent>(shooter).Coordinates);
            Assert.That(trackers.TryPlant((tracker, SEntMan.GetComponent<NCGpsTrackerComponent>(tracker)), target, shooter), Is.True);
            Assert.That(containers.IsEntityInContainer(tracker), Is.True);
            Assert.That(Server.System<NCMapCoordinatesSystem>().TryGetCoordinates(target, out var at), Is.True);
            var contacts = new List<NCCityMapContact>();
            trackers.AddPoliceContacts(at.NetworkId, contacts);
            Assert.That(contacts, Has.Count.EqualTo(1));
            Assert.That(trackers.Sweep(target), Is.EqualTo(1));
            Assert.That(containers.IsEntityInContainer(tracker), Is.False);
            contacts.Clear();
            trackers.AddPoliceContacts(at.NetworkId, contacts);
            Assert.That(contacts, Is.Empty);

            // A scan of the dead body gives the time of death.
            Server.System<MobStateSystem>().ChangeMobState(target, MobState.Dead);
            Assert.That(SEntMan.HasComponent<NCTimeOfDeathComponent>(target), Is.True);
            Assert.That(SEntMan.HasComponent<NCWoundContainerComponent>(target), Is.True);
            var bodyScan = new NCForensicFindingsEvent(scanner, shooter);
            SEntMan.EventBus.RaiseLocalEvent(target, bodyScan);
            Assert.That(bodyScan.Lines, Does.Contain(loc.GetString("nc-postmortem-dead", ("minutes", 0))));
        });
    }
}
