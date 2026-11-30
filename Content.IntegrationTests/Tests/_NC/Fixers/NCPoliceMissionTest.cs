// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._NC.Fixers;
using Content.Server._NC.Forensics;
using Content.Server._NC.Identity;
using Content.Server._NC.ZLevels.Core;
using Content.Shared._NC.City.Map;
using Content.Shared._NC.Fixers;
using Content.Shared._NC.Forensics;
using Content.Shared._NC.Identity;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Storage.EntitySystems;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._NC.Fixers;

/// <summary>
/// The detective's jobs: a scene is worked by scanning every clue and handing the evidence in sealed bags, a tail
/// needs a GPS tracker on the subject and a crew that keeps its distance, and a search area shows as a circle
/// around the place instead of an exact marker.
/// </summary>
[TestFixture]
[TestOf(typeof(NCFixerMissionSystem))]
[NonParallelizable]
public sealed class NCPoliceMissionTest : GameTest
{
    [TestPrototypes]
    private const string Prototypes = @"
- type: ncFixerMission
  id: NCTestScene
  fixer: NCFixerVlad
  tier: NCMissionTierModerate
  kind: Investigation
  name: nc-fixer-mission-vlad-debtor
  owner: Neutral
  reward: 100
  weight: 0
  searchRadius: 20
  props:
  - spawn: NCTestClueEvidence
  - spawn: NCTestClueNote

- type: ncFixerMission
  id: NCTestTail
  fixer: NCFixerTabitha
  tier: NCMissionTierModerate
  kind: Tail
  name: nc-fixer-mission-vlad-debtor
  owner: Neutral
  tailDestination: Bozos
  item: NCTestTailSubject
  reconPoints: 1
  tailLinger: 1
  reward: 100
  weight: 0

- type: entity
  parent: BaseItem
  id: NCTestClueEvidence
  components:
  - type: Item
    size: Tiny
  - type: NCMissionClue
    evidence: true

- type: entity
  parent: BaseItem
  id: NCTestClueNote
  components:
  - type: NCMissionClue
    hint: nc-ballistics-issuer-personal

- type: entity
  id: NCTestTailSubject
  components:
  - type: MobState
    allowedStates: [ Alive, Critical, Dead ]

- type: entity
  parent: CartridgePistol
  id: NCTestPresetCasing
  components:
  - type: NCPresetBallistics
    serial: QX-7781-D
    holder: nc-ballistics-issuer-personal
";

    public override PoolSettings PoolSettings => new()
    {
        Connected = false,
        Dirty = true,
    };

    /// <summary>A floored test map placed in a Z-network, so its places have city coordinates.</summary>
    private async Task<Robust.UnitTesting.Pool.TestMapData> CreateCityMap()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitPost(() =>
        {
            var maps = Server.System<SharedMapSystem>();
            var plating = Server.ResolveDependency<ITileDefinitionManager>()["Plating"].TileId;
            for (var x = -4; x <= 40; x++)
            {
                for (var y = -6; y <= 6; y++)
                    maps.SetTile(map.Grid, new Vector2i(x, y), new Tile(plating));
            }

            var zLevels = Server.System<NCZLevelsSystem>();
            var network = zLevels.CreateMapNetwork();
            Assert.That(zLevels.TryAddMapsIntoNetwork(network, new Dictionary<EntityUid, int> { [map.MapUid] = 0 }), Is.True);
        });

        return map;
    }

    private EntityUid SpawnWorker(EntityCoordinates coords, int profile)
    {
        var minds = Server.System<SharedMindSystem>();
        var worker = SEntMan.SpawnEntity("MobHuman", coords);
        SEntMan.EnsureComponent<MindContainerComponent>(worker);
        var mind = minds.CreateMind(null).Owner;
        minds.TransferTo(mind, worker);
        SEntMan.EnsureComponent<NCCharacterIdentityComponent>(mind).CharacterId = new NCCharacterId(profile);
        return worker;
    }

    private List<EntityUid> Clues()
    {
        var clues = new List<EntityUid>();
        var query = SEntMan.EntityQueryEnumerator<NCMissionClueComponent>();
        while (query.MoveNext(out var uid, out _))
            clues.Add(uid);
        return clues;
    }

    [Test]
    public async Task SceneNeedsEveryClueReadAndTheEvidenceSealed()
    {
        var missions = Server.System<NCFixerMissionSystem>();
        var map = await CreateCityMap();
        EntityUid worker = default, drop = default, objective = default;
        const int profile = 990501;

        await Server.WaitAssertion(() =>
        {
            var coords = map.GridCoords;
            var fixerUid = SEntMan.SpawnEntity("NCFixerVlad", coords);
            drop = SEntMan.SpawnEntity("NCFixerDeadDropVlad", coords.Offset(new Vector2(2, 0)));
            objective = SEntMan.SpawnEntity("NCMissionMarkerObjectiveNeutral", coords.Offset(new Vector2(10, 0)));
            worker = SpawnWorker(coords, profile);
            var fixer = new Entity<NCFixerComponent>(fixerUid, SEntMan.GetComponent<NCFixerComponent>(fixerUid));
            Assert.That(missions.TrySetOffer("NCFixerVlad", worker, 0, "NCTestScene"), Is.True);
            Assert.That(missions.TryAccept(fixer, 0, worker), Is.True);
        });

        await Pair.RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            // The search area: a circle around the place, and only the district in the job window.
            var markers = new List<NCCityMapMarker>();
            var collect = new NCCityMapCollectMarkersEvent(markers);
            SEntMan.EventBus.RaiseLocalEvent(worker, ref collect);
            var area = markers.Single(marker => marker.Radius > 0f);
            Assert.That(area.Radius, Is.EqualTo(20f));
            var place = SEntMan.GetComponent<TransformComponent>(objective).LocalPosition;
            Assert.That((area.Position - place).Length(), Is.LessThanOrEqualTo(20f * 2f / 3f + 0.01f));
            var info = SEntMan.GetComponent<NCActiveMissionComponent>(worker);
            Assert.That(info.Objective?.SearchRadius, Is.EqualTo(20));
            Assert.That(info.Objective?.Building, Is.Null);

            var clues = Clues();
            Assert.That(clues, Has.Count.EqualTo(2));
            var scanner = SEntMan.SpawnEntity("ForensicScanner", map.GridCoords);
            foreach (var clue in clues)
            {
                var scan = new NCForensicFindingsEvent(scanner, worker);
                SEntMan.EventBus.RaiseLocalEvent(clue, scan);
            }

            // Every clue read, but the evidence is not handed in yet.
            Assert.That(missions.TryGetActiveMission(profile, out _, out var status), Is.True);
            Assert.That(status, Is.EqualTo(NCFixerMissionStatus.Active));

            var evidence = clues.Single(clue => SEntMan.GetComponent<NCMissionClueComponent>(clue).Evidence);
            var bag = SEntMan.SpawnEntity("NCEvidenceBag", map.GridCoords);
            var containers = Server.System<SharedContainerSystem>();
            Assert.That(containers.Insert(evidence, containers.GetContainer(bag, "storagebase")), Is.True);
            Assert.That(SEntMan.GetComponent<NCEvidenceBagComponent>(bag).State, Is.EqualTo(NCEvidenceSealState.Sealed));
            Assert.That(Server.System<SharedEntityStorageSystem>().Insert(bag, drop), Is.True);
        });

        await Pair.RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(missions.TryGetActiveMission(profile, out _, out var status), Is.True);
            Assert.That(status, Is.EqualTo(NCFixerMissionStatus.AwaitingPayment), "sealed evidence in the drop closes the scene");
        });
    }

    [Test]
    public async Task LooseEvidenceFailsTheScene()
    {
        var missions = Server.System<NCFixerMissionSystem>();
        var map = await Pair.CreateTestMap();
        EntityUid worker = default, drop = default;
        const int profile = 990502;

        await Server.WaitAssertion(() =>
        {
            var coords = map.GridCoords;
            var fixerUid = SEntMan.SpawnEntity("NCFixerVlad", coords);
            drop = SEntMan.SpawnEntity("NCFixerDeadDropVlad", coords.Offset(new Vector2(2, 0)));
            SEntMan.SpawnEntity("NCMissionMarkerObjectiveNeutral", coords.Offset(new Vector2(10, 0)));
            worker = SpawnWorker(coords, profile);
            var fixer = new Entity<NCFixerComponent>(fixerUid, SEntMan.GetComponent<NCFixerComponent>(fixerUid));
            Assert.That(missions.TrySetOffer("NCFixerVlad", worker, 0, "NCTestScene"), Is.True);
            Assert.That(missions.TryAccept(fixer, 0, worker), Is.True);
            var evidence = Clues().Single(clue => SEntMan.GetComponent<NCMissionClueComponent>(clue).Evidence);
            Assert.That(Server.System<SharedEntityStorageSystem>().Insert(evidence, drop), Is.True);
        });

        await Pair.RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(missions.TryGetActiveMission(profile, out _, out _), Is.False, "loose evidence is worthless");
        });
    }

    [Test]
    public async Task TailNeedsATrackerOnTheSubject()
    {
        var missions = Server.System<NCFixerMissionSystem>();
        var trackers = Server.System<NCGpsTrackerSystem>();
        var transform = Server.System<SharedTransformSystem>();
        var map = await CreateCityMap();
        EntityUid worker = default, subject = default, hideout = default;
        const int profile = 990503;

        await Server.WaitAssertion(() =>
        {
            var coords = map.GridCoords;
            var fixerUid = SEntMan.SpawnEntity("NCFixerTabitha", coords);
            SEntMan.SpawnEntity("NCMissionMarkerObjectiveNeutral", coords.Offset(new Vector2(6, 0)));
            hideout = SEntMan.SpawnEntity("NCMissionMarkerObjectiveBozos", coords.Offset(new Vector2(30, 0)));
            worker = SpawnWorker(coords, profile);
            var fixer = new Entity<NCFixerComponent>(fixerUid, SEntMan.GetComponent<NCFixerComponent>(fixerUid));
            Assert.That(missions.TrySetOffer("NCFixerTabitha", worker, 0, "NCTestTail"), Is.True);
            Assert.That(missions.TryAccept(fixer, 0, worker), Is.True);
            var query = SEntMan.EntityQueryEnumerator<NCMissionEntityComponent>();
            while (query.MoveNext(out var uid, out _))
            {
                if (SEntMan.GetComponent<MetaDataComponent>(uid).EntityPrototype?.ID == "NCTestTailSubject")
                    subject = uid;
            }

            Assert.That(subject, Is.Not.EqualTo(default(EntityUid)));
            var tracker = SEntMan.SpawnEntity("NCGpsTracker", coords);
            Assert.That(trackers.TryPlant((tracker, SEntMan.GetComponent<NCGpsTrackerComponent>(tracker)), subject), Is.True);
        });

        // The crew is around (six tiles off, out of the subject's face): the subject lingers, then sets off.
        await Pair.RunSeconds(4);
        await Server.WaitAssertion(() =>
        {
            Assert.That(missions.TryGetActiveMission(profile, out _, out var status), Is.True);
            Assert.That(status, Is.EqualTo(NCFixerMissionStatus.Active));
            transform.SetCoordinates(subject, SEntMan.GetComponent<TransformComponent>(hideout).Coordinates);
        });

        await Pair.RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(missions.TryGetActiveMission(profile, out _, out var status), Is.True);
            Assert.That(status, Is.EqualTo(NCFixerMissionStatus.AwaitingPayment), "the tracker led to the hideout");
        });
    }

    [Test]
    public async Task ATailInTheSubjectsFaceIsSpotted()
    {
        var missions = Server.System<NCFixerMissionSystem>();
        var transform = Server.System<SharedTransformSystem>();
        var map = await CreateCityMap();
        EntityUid worker = default, start = default;
        const int profile = 990504;

        await Server.WaitAssertion(() =>
        {
            var coords = map.GridCoords;
            var fixerUid = SEntMan.SpawnEntity("NCFixerTabitha", coords);
            start = SEntMan.SpawnEntity("NCMissionMarkerObjectiveNeutral", coords.Offset(new Vector2(6, 0)));
            SEntMan.SpawnEntity("NCMissionMarkerObjectiveBozos", coords.Offset(new Vector2(30, 0)));
            worker = SpawnWorker(coords, profile);
            var fixer = new Entity<NCFixerComponent>(fixerUid, SEntMan.GetComponent<NCFixerComponent>(fixerUid));
            Assert.That(missions.TrySetOffer("NCFixerTabitha", worker, 0, "NCTestTail"), Is.True);
            Assert.That(missions.TryAccept(fixer, 0, worker), Is.True);
            transform.SetCoordinates(worker, SEntMan.GetComponent<TransformComponent>(start).Coordinates.Offset(new Vector2(1, 0)));
        });

        await Pair.RunSeconds(11);
        await Server.WaitAssertion(() =>
        {
            Assert.That(missions.TryGetActiveMission(profile, out _, out _), Is.False, "standing in the subject's face blows the tail");
        });
    }

    /// <summary>A serial on story evidence leads to its register entry though the gun is nowhere in the city.</summary>
    [Test]
    public async Task RegisterOutlivesTheGun()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            SEntMan.SpawnEntity("NCTestPresetCasing", map.GridCoords);
            var lookup = Server.System<NCForensicLookupSystem>();
            Assert.That(lookup.TryLookup("qx 7781 d", out var kind, out var name, out _), Is.True);
            Assert.That(kind, Is.EqualTo(NCForensicMatchKind.WeaponRegistered));
            Assert.That(name, Is.EqualTo(Server.ResolveDependency<Robust.Shared.Localization.ILocalizationManager>().GetString("nc-ballistics-issuer-personal")));
        });
    }
}
