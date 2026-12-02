// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._NC.LivingCity.Police;
using Content.Server._NC.LivingCity.Time;
using Content.Server._NC.Persistence;
using Content.Server._NC.Police;
using Content.Server.Database;
using Content.Server.GameTicking;
using Content.Shared._NC.Configuration;
using Content.Shared._NC.Identity;
using Content.Shared._NC.LivingCity.Police;
using Content.Shared._NC.Persistence.Identity;
using Content.Shared.Database._NC.Police;
using Content.Shared.Preferences;
using Robust.Shared.Network;

namespace Content.IntegrationTests.Tests._NC.Police;

[TestFixture]
[TestOf(typeof(NCPoliceRecordsSystem))]
[NonParallelizable]
public sealed class NCPoliceRecordsMemoryTest : GameTest
{
    public override PoolSettings PoolSettings => new()
    {
        Connected = false,
        Dirty = true,
        InLobby = true,
    };

    /// <summary>
    /// With persistence off, a status, a case and a fine set in the round show up through the records system, never
    /// reach the database, and are gone once the persistence reset drops the round's state.
    /// </summary>
    [Test]
    public async Task WithoutPersistenceRecordsLiveInMemoryUntilReset()
    {
        var ticker = Server.System<GameTicker>();
        var mode = Server.System<NCPersistenceModeSystem>();
        var records = Server.System<NCPoliceRecordsSystem>();
        var fines = Server.System<NCPoliceFineRegistrySystem>();
        var clock = Server.System<NCActiveWorldTimeSystem>();
        var db = Server.ResolveDependency<IServerDbManager>();

        var suspect = new NCCharacterId((await db.InitPrefsAsync(new NetUserId(Guid.NewGuid()),
            new HumanoidCharacterProfile(), CancellationToken.None)).Profiles.Single().Id);
        var officer = new NCCharacterId((await db.InitPrefsAsync(new NetUserId(Guid.NewGuid()),
            new HumanoidCharacterProfile(), CancellationToken.None)).Profiles.Single().Id);

        await OverrideCVar(Side.Server, NCCVars.PersistenceEnabled, false);
        await Server.WaitPost(() => ticker.StartRound());
        await PoolManager.WaitUntil(Server, () => clock.IsReady);
        Assert.That(mode.Enabled, Is.False);

        NCPoliceRecordData? status = null;
        NCPoliceCaseData? policeCase = null;
        NCPoliceFineMutationResult? fine = null;
        await Server.WaitPost(async () =>
        {
            policeCase = await records.Store.CreateCaseAsync("Casings", "Shots near the diner.", suspect, officer,
                "Officer");
            fine = await fines.CreateAsync(NCPartyRef.ForCharacter(suspect), "Article 1", "Jaywalking", 100,
                TimeSpan.FromHours(1), NCPartyRef.ForCharacter(officer), "test");
            status = await records.PersistStatusAsync(suspect, NCPoliceOperationalStatus.Wanted, "Armed", officer,
                "Officer");
        });
        await PoolManager.WaitUntil(Server, () => status != null && policeCase != null && fine != null);

        Assert.Multiple(() =>
        {
            Assert.That(status!.Status, Is.EqualTo(NCPoliceOperationalStatus.Wanted));
            Assert.That(policeCase!.Id, Is.EqualTo(1), "In-memory ids count from one each round.");
            Assert.That(policeCase.Subjects.Single().CharacterId, Is.EqualTo(suspect));
            Assert.That(fine!.Status, Is.EqualTo(NCPoliceFineMutationStatus.Applied));
        });

        IReadOnlyList<NCPoliceCaseData>? cases = null;
        IReadOnlyList<NCPoliceRecordEventData>? history = null;
        IReadOnlyList<NCPoliceFineRecord>? page = null;
        NCPoliceRecordData? found = null;
        NCPoliceCaseData? withReport = null;
        await Server.WaitPost(async () =>
        {
            withReport = await records.Store.AddCaseEntryAsync(policeCase!.Id, "Found casings.", officer, "Officer");
            found = (await records.Store.SearchRecordsAsync(string.Empty, 100))
                .Single(value => value.CharacterId == suspect);
            history = await records.Store.GetRecordHistoryAsync(suspect, 10);
            cases = await records.Store.GetCasesAsync(10);
            page = await fines.GetPageAsync(10);
        });
        await PoolManager.WaitUntil(Server, () => page != null);

        var storedRecord = await db.GetNCPoliceRecordAsync(suspect);
        var storedCases = await db.GetNCPoliceCasesAsync(100);
        Assert.Multiple(() =>
        {
            Assert.That(found!.Status, Is.EqualTo(NCPoliceOperationalStatus.Wanted), "Search overlays the round's status.");
            Assert.That(history!.Single().NewStatus, Is.EqualTo(NCPoliceOperationalStatus.Wanted));
            Assert.That(cases!.Single().Id, Is.EqualTo(policeCase!.Id));
            Assert.That(withReport!.Entries.Single().EntryType, Is.EqualTo(NCPoliceCaseEntryType.Report));
            Assert.That(page!.Single().Snapshot.FineId, Is.EqualTo(fine!.Fine!.Snapshot.FineId));
            Assert.That(storedRecord!.Status, Is.EqualTo(NCPoliceOperationalStatus.None), "Nothing reached the database.");
            Assert.That(storedCases.Any(value => value.Title == "Casings"), Is.False);
        });

        NCPoliceRecordData? afterReset = null;
        await Server.WaitPost(async () =>
        {
            mode.RaiseReset();
            cases = await records.Store.GetCasesAsync(10);
            history = await records.Store.GetRecordHistoryAsync(suspect, 10);
            page = await fines.GetPageAsync(10);
            afterReset = await records.Store.GetRecordAsync(suspect);
        });
        await PoolManager.WaitUntil(Server, () => afterReset != null);

        Assert.Multiple(() =>
        {
            Assert.That(afterReset!.Status, Is.EqualTo(NCPoliceOperationalStatus.None));
            Assert.That(history, Is.Empty);
            Assert.That(cases, Is.Empty);
            Assert.That(page, Is.Empty);
        });

        await Server.WaitPost(() => ticker.RestartRound());
    }
}
