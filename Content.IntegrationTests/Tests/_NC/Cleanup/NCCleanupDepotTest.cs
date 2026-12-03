// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using Content.IntegrationTests.Fixtures;
using Content.Server._NC.Bank;
using Content.Server._NC.Cleanup;
using Content.Server._NC.Identity;
using Content.Shared._NC.Cleanup;
using Content.Shared._NC.Identity;
using Content.Shared._NC.Pawn;
using Content.Shared.FixedPoint;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Roles;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._NC.Cleanup;

[TestFixture]
[TestOf(typeof(NCCleanupSystem))]
[NonParallelizable]
public sealed class NCCleanupDepotTest : GameTest
{
    public override PoolSettings PoolSettings => new()
    {
        Connected = false,
        Dirty = true,
    };

    private EntityUid SpawnWorker(NCBankSystem bank, Robust.Shared.Map.EntityCoordinates coords, string job, int profile, out NCBankAccountRecord account)
    {
        var minds = Server.System<SharedMindSystem>();
        var roles = Server.System<SharedRoleSystem>();
        var worker = SEntMan.SpawnEntity(null, coords);
        SEntMan.EnsureComponent<MindContainerComponent>(worker);
        var mind = minds.CreateMind(null).Owner;
        minds.TransferTo(mind, worker);
        roles.MindAddJobRole(mind, jobPrototype: job);
        SEntMan.EnsureComponent<NCCharacterIdentityComponent>(mind).CharacterId = new NCCharacterId(profile);

        // The test characters have no stored accounts: register a plain one for the profile.
        account = new NCBankAccountRecord(profile, $"NC-{profile}", profile, null, 0);
        var byProfile = (Dictionary<int, NCBankAccountRecord>) typeof(NCBankSystem)
            .GetField("_byProfile", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(bank)!;
        byProfile[profile] = account;
        return worker;
    }

    /// <summary>
    /// A cleaner sends what lies on the pallet: every entity (crate contents included) pays 5, 30% goes to the worker,
    /// 70% to the Zhirafa budget, the goods vanish, printed items stay and strangers are refused.
    /// </summary>
    [Test]
    public async Task SendingThePalletPaysTheSplitAndClearsIt()
    {
        var depots = Server.System<NCCleanupSystem>();
        var bank = Server.System<NCBankSystem>();
        await PoolManager.WaitUntil(Server, () => bank.Ready);
        var map = await Pair.CreateTestMap();

        await Server.WaitAssertion(() =>
        {
            var coords = map.GridCoords;
            var terminal = SEntMan.SpawnEntity("NCCleanupDepotTerminal", coords);
            var pallet = SEntMan.SpawnEntity("NCCleanupPallet", coords.Offset(new Vector2(1, 0)));
            var depot = new Entity<NCCleanupDepotComponent>(terminal, SEntMan.GetComponent<NCCleanupDepotComponent>(terminal));
            var palletCoords = SEntMan.GetComponent<TransformComponent>(pallet).Coordinates;

            var cleaner = SpawnWorker(bank, coords, "ZhirafaJanitor", 990201, out var cleanerAccount);
            var stranger = SpawnWorker(bank, coords, "Passenger", 990202, out var strangerAccount);

            Assert.That(depots.TrySend(depot, cleaner), Is.False, "An empty pallet pays nothing.");

            var crate = SEntMan.SpawnEntity("CrateGenericSteel", palletCoords);
            var storage = Server.System<Content.Shared.Storage.EntitySystems.SharedEntityStorageSystem>();
            var items = new List<EntityUid>();
            for (var i = 0; i < 4; i++)
            {
                var item = SEntMan.SpawnEntity("Wrench", palletCoords);
                if (i % 2 == 0)
                    storage.Insert(item, crate);
                items.Add(item);
            }

            var printed = SEntMan.SpawnEntity("Wrench", palletCoords);
            SEntMan.AddComponent<NCPrintedItemComponent>(printed);

            Assert.That(depots.TrySend(depot, stranger), Is.False, "Only the cleaning staff may hand in.");
            Assert.That(strangerAccount.Balance, Is.EqualTo(0));

            Assert.That(bank.TryGetDepartmentAccount("Zhirafa", out var budget), Is.True);
            var budgetBefore = budget.Balance;
            // The crate counts as an item too: 4 wrenches + the crate.
            const int count = 5;
            Assert.That(depots.TrySend(depot, cleaner), Is.True);
            Assert.Multiple(() =>
            {
                Assert.That(cleanerAccount.Balance, Is.EqualTo((long) System.Math.Round(count * 5 * 0.3, System.MidpointRounding.AwayFromZero)));
                Assert.That(budget.Balance - budgetBefore, Is.EqualTo(count * 5 - cleanerAccount.Balance));
            });
        });

        await Server.WaitRunTicks(2);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Count<NCPrintedItemComponent>(), Is.EqualTo(1), "The printed item is refused and stays.");
        });
    }

    /// <summary>Mopped dirt pays per 10 units, the remainder carries over, strangers earn nothing.</summary>
    [Test]
    public async Task MoppingPaysByVolume()
    {
        var bank = Server.System<NCBankSystem>();
        await PoolManager.WaitUntil(Server, () => bank.Ready);
        var map = await Pair.CreateTestMap();

        await Server.WaitAssertion(() =>
        {
            var coords = map.GridCoords;
            var cleaner = SpawnWorker(bank, coords, "ZhirafaJanitor", 990211, out var account);
            var stranger = SpawnWorker(bank, coords, "Passenger", 990212, out var strangerAccount);
            var puddle = SEntMan.SpawnEntity(null, coords);

            var ev = new NCPuddleMoppedEvent(cleaner, puddle, FixedPoint2.New(25));
            SEntMan.EventBus.RaiseEvent(Robust.Shared.GameObjects.EventSource.Local, ref ev);
            var afterFirst = account.Balance;
            Assert.That(afterFirst, Is.EqualTo(3), "Two units of ten: 10 eddies, 30% = 3.");

            ev = new NCPuddleMoppedEvent(cleaner, puddle, FixedPoint2.New(5));
            SEntMan.EventBus.RaiseEvent(Robust.Shared.GameObjects.EventSource.Local, ref ev);
            Assert.That(account.Balance, Is.EqualTo(afterFirst + 2), "The leftover 5 and 5 more make one more unit: 5 eddies, 30% rounds to 2.");

            ev = new NCPuddleMoppedEvent(stranger, puddle, FixedPoint2.New(100));
            SEntMan.EventBus.RaiseEvent(Robust.Shared.GameObjects.EventSource.Local, ref ev);
            Assert.That(strangerAccount.Balance, Is.EqualTo(0));
        });
    }
}
