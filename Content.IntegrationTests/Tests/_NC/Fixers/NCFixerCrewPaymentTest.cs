// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._NC.Fixers;
using Content.Server._NC.Identity;
using Content.Shared._NC.Fixers;
using Content.Shared._NC.Identity;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Storage.EntitySystems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests._NC.Fixers;

/// <summary>How a crew is paid for a job.</summary>
[TestFixture]
[TestOf(typeof(NCFixerMissionSystem))]
[NonParallelizable]
public sealed class NCFixerCrewPaymentTest : GameTest
{
    // A crew job leaves the pair unfit for the next fixer tests, so this pair is not reused.
    public override PoolSettings PoolSettings => new()
    {
        Connected = false,
        Dirty = true,
        Destructive = true,
    };

    private (EntityUid Worker, int Profile) SpawnWorker(EntityCoordinates coords, int profile)
    {
        var minds = Server.System<SharedMindSystem>();
        var worker = SEntMan.SpawnEntity("MobHuman", coords);
        SEntMan.EnsureComponent<MindContainerComponent>(worker);
        var mind = minds.CreateMind(null).Owner;
        minds.TransferTo(mind, worker);
        SEntMan.EnsureComponent<NCCharacterIdentityComponent>(mind).CharacterId = new NCCharacterId(profile);
        return (worker, profile);
    }

    /// <summary>Anyone on the crew can collect a reward the fixer pays in person, not only the leader.</summary>
    [Test]
    public async Task CrewMemberCollectsTheInPersonPayment()
    {
        var missions = Server.System<NCFixerMissionSystem>();
        var map = await Pair.CreateTestMap();
        Entity<NCFixerComponent> fixer = default;
        EntityUid leader = default;
        EntityUid mate = default;
        var leaderProfile = 0;
        var mateProfile = 0;

        await Server.WaitAssertion(() =>
        {
            var coords = map.GridCoords;
            var fixerUid = SEntMan.SpawnEntity("NCFixerVlad", coords);
            SEntMan.SpawnEntity("NCMissionMarkerDeadDropNeutral", coords.Offset(new System.Numerics.Vector2(4, 0)));
            (leader, leaderProfile) = SpawnWorker(coords, 900011);
            (mate, mateProfile) = SpawnWorker(coords, 900012);
            fixer = new Entity<NCFixerComponent>(fixerUid, SEntMan.GetComponent<NCFixerComponent>(fixerUid));

            Assert.That(missions.TrySetOffer("NCFixerVlad", leader, 0, "NCFixerVladPush"), Is.True);
            Assert.That(missions.TryAccept(fixer, 0, leader), Is.True);
            Assert.That(missions.TryInvite(fixer, leader, mate), Is.True);
            Assert.That(missions.TryJoinCrew(fixer, mate, leaderProfile), Is.True);

            var spawned = missions.GetMissionEntities(leaderProfile);
            var brick = spawned.First(uid => SEntMan.GetComponent<MetaDataComponent>(uid).EntityPrototype?.ID == "NCMissionDrugBrick");
            var drop = spawned.First(uid => SEntMan.HasComponent<NCFixerDeadDropComponent>(uid));
            Assert.That(Server.System<SharedEntityStorageSystem>().Insert(brick, drop), Is.True);
        });

        await Pair.RunSeconds(2);

        await Server.WaitAssertion(() =>
        {
            Assert.That(missions.TryGetActiveMission(mateProfile, out _, out var status), Is.True);
            Assert.That(status, Is.EqualTo(NCFixerMissionStatus.AwaitingPayment));
            Assert.That(missions.TryAddBonus(leaderProfile, 50), Is.True, "A bonus waits with the unpaid reward.");
            Assert.That(missions.TryCollectPayment(fixer, mate), Is.True, "The crew member collects the money.");
            Assert.That(missions.TryAddBonus(leaderProfile, 50), Is.False, "Once paid, the job takes no more bonuses.");
            Assert.That(missions.TryGetActiveMission(leaderProfile, out _, out _), Is.False);
            Assert.That(missions.TryCollectPayment(fixer, leader), Is.False, "The reward is paid only once.");
        });
    }
}
