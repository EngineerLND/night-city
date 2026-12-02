// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System;
using System.Linq;
using System.Threading;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._NC.Bank;
using Content.Server._NC.LivingCity.Time;
using Content.Server._NC.Persistence;
using Content.Server.Database;
using Content.Server.GameTicking;
using Content.Shared._NC.Configuration;
using Content.Shared._NC.Persistence.Time;
using Content.Shared.Preferences;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Robust.Shared.Configuration;
using Robust.Shared.Log;
using Robust.Shared.Network;
using Robust.Shared.Serialization.Manager;
using Robust.UnitTesting;

namespace Content.IntegrationTests.Tests._NC.Persistence;

[TestFixture]
[TestOf(typeof(NCPersistenceModeSystem))]
[NonParallelizable]
public sealed class NCPersistenceSwitchTest : GameTest
{
    public override PoolSettings PoolSettings => new()
    {
        Connected = false,
        Dirty = true,
        InLobby = true,
    };

    /// <summary>
    /// A round started with persistence off keeps its accounts in memory only, and the next round with it on goes
    /// back to the stored ones.
    /// </summary>
    [Test]
    public async Task WithoutPersistenceTheBankLivesInMemoryForTheRound()
    {
        var ticker = Server.System<GameTicker>();
        var mode = Server.System<NCPersistenceModeSystem>();
        var bank = Server.System<NCBankSystem>();
        var clock = Server.System<NCActiveWorldTimeSystem>();

        await OverrideCVar(Side.Server, NCCVars.PersistenceEnabled, false);
        await Server.WaitPost(() => ticker.StartRound());
        await PoolManager.WaitUntil(Server, () => bank.Ready && clock.TryGetCurrentTime(out _, out _));
        await Server.WaitAssertion(() =>
        {
            Assert.That(mode.Enabled, Is.False);
            Assert.That(bank.TryGetDepartmentAccount("NCPD", out var ncpd), Is.True);
            Assert.That(ncpd.Id, Is.LessThan(0), "The department account was opened in memory, not loaded.");
        });

        await Server.WaitPost(() => ticker.RestartRound());
        await OverrideCVar(Side.Server, NCCVars.PersistenceEnabled, true);
        await Server.WaitPost(() => ticker.StartRound());
        await PoolManager.WaitUntil(Server, () => bank.Ready && clock.TryGetCurrentTime(out _, out _));
        await Server.WaitAssertion(() =>
        {
            Assert.That(mode.Enabled, Is.True);
            Assert.That(bank.TryGetDepartmentAccount("NCPD", out var ncpd), Is.True);
            Assert.That(ncpd.Id, Is.GreaterThan(0), "The stored department account is back.");
        });

        await Server.WaitPost(() => ticker.RestartRound());
    }

    /// <summary>
    /// Wiping players deletes every character with what it carried and ends every lease; organization accounts stay.
    /// </summary>
    [Test]
    public async Task WipingPlayersForgetsCharactersAndWhatTheyCarried()
    {
        var db = GetDb(Server);
        var user = new NetUserId(Guid.NewGuid());
        var preference = await db.InitPrefsAsync(user, new HumanoidCharacterProfile());
        var profile = preference.Profiles.Single().Id;

        await db.SetNCStreetReputationAsync(profile, 40);
        var account = await db.GetOrCreateNCCharacterBankAccountAsync(profile, 100);
        var department = await db.GetOrCreateNCDepartmentBankAccountAsync("NCPD", 5000);
        await db.SetNCPropertyAsync(new NCPropertyData("test-flat", profile, 1000, 3, IsHome: true));

        await db.WipeNCPlayersAsync();

        var property = (await db.GetNCPropertiesAsync()).Single(value => value.PropertyId == "test-flat");
        var preferences = await db.GetPlayerPreferencesAsync(user, CancellationToken.None);
        var reputation = await db.GetNCStreetReputationAsync(profile);
        var characterAccount = await db.GetNCBankAccountAsync(account!.Account.Id);
        var departmentAccount = await db.GetNCBankAccountAsync(department.Account.Id);
        Assert.Multiple(() =>
        {
            Assert.That(preferences, Is.Null, "The player has no characters left; a fresh one is made on the next load.");
            Assert.That(reputation, Is.Zero);
            Assert.That(characterAccount, Is.Null);
            Assert.That(departmentAccount, Is.Not.Null, "Organization accounts are not player state.");
            Assert.That(property.TenantProfileId, Is.Null);
            Assert.That(property.IsHome, Is.False);
            Assert.That(property.KeyVersion, Is.EqualTo(4), "The old tenant's cards no longer open the doors.");
        });
    }

    /// <summary>Wiping the map drops what the world owns in the snapshots and keeps the characters' parts.</summary>
    [Test]
    public async Task WipingTheMapKeepsTheCharacters()
    {
        var db = GetDb(Server);
        var preference = await db.InitPrefsAsync(new NetUserId(Guid.NewGuid()), new HumanoidCharacterProfile());
        var owner = preference.Profiles.Single().Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var sections = new[]
        {
            Section("system-metadata", "world", "epoch", "{}"),
            Section("city-map-delta", "world", "city", "the-city"),
            Section("player-possessions", "character", owner, "the-items"),
        };

        var epoch = NCSessionEpoch.New();
        var clock = await db.StartNCActiveWorldSessionAsync(epoch);
        var id = Guid.NewGuid();
        var committed = await db.CommitNCRoundSnapshotAsync(new(id, epoch.Value, clock.Time.Ticks, 1,
            "test", 1, "", Checksum(sections), DateTime.UtcNow, sections, []));
        Assert.That(committed.Status, Is.EqualTo(NCRoundSnapshotCommitStatus.Committed));

        await db.WipeNCMapAsync();

        var city = await db.GetNCRoundSnapshotSectionsAsync(id, "city-map-delta", "world", "city");
        var metadata = await db.GetNCRoundSnapshotSectionsAsync(id, "system-metadata", "world", "epoch");
        var items = await db.GetNCRoundSnapshotSectionsAsync(id, "player-possessions", "character", owner);
        Assert.Multiple(() =>
        {
            Assert.That(city, Is.Empty);
            Assert.That(metadata, Has.Count.EqualTo(1));
            Assert.That(items, Has.Count.EqualTo(1));
        });
    }

    private static string Hash(string value) => Convert.ToHexStringLower(
        System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value)));

    private static NCRoundSnapshotSectionWrite Section(string type, string ownerType, string owner, string payload)
        => new(type, ownerType, owner, 0, 1, 1, payload, Hash(payload));

    private static string Checksum(NCRoundSnapshotSectionWrite[] sections) => Hash(string.Join('\n', sections
        .OrderBy(value => value.SectionType, StringComparer.Ordinal)
        .ThenBy(value => value.OwnerType, StringComparer.Ordinal)
        .ThenBy(value => value.OwnerId, StringComparer.Ordinal)
        .ThenBy(value => value.ChunkIndex)
        .Select(value => $"{value.SectionType}\u001f{value.OwnerType}\u001f{value.OwnerId}\u001f{value.ChunkIndex}" +
                         $"\u001f{value.FormatVersion}\u001f{value.EntityCount}\u001f{value.Checksum}")));

    /// <summary>A private in-memory database, so a wipe cannot reach the pool's shared one.</summary>
    private static ServerDbSqlite GetDb(RobustIntegrationTest.ServerIntegrationInstance server)
    {
        var configuration = server.ResolveDependency<IConfigurationManager>();
        var serialization = server.ResolveDependency<ISerializationManager>();
        var operationsLog = server.ResolveDependency<ILogManager>().GetSawmill("db.ops");
        var options = new DbContextOptionsBuilder<SqliteServerDbContext>();
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        options.UseSqlite(connection);
        var captured = options.Options;
        return new ServerDbSqlite(() => captured, true, configuration, true, operationsLog, serialization);
    }
}
