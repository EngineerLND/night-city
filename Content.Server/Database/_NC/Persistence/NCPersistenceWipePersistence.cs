// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace Content.Server.Database;

public partial interface IServerDbManager
{
    /// <summary>
    /// Forgets the stored city: every part of every round snapshot the world owns (the city map delta and the
    /// pharmacology batches, formulas and journal) except its metadata. The next round loads the mapper baseline.
    /// </summary>
    Task WipeNCMapAsync();

    /// <summary>
    /// Forgets every player character: all profiles (players create new characters), the parts of round snapshots
    /// characters own, and everything kept per character — bank accounts, leases, faction standings, street reputation,
    /// skills, medical snapshots, cyberware preset grants, trauma plans, police records, cases, warrants and fines and
    /// the wanted, fine and humanity registries. Organization accounts, fee rates and salaries stay.
    /// </summary>
    Task WipeNCPlayersAsync();
}

public sealed partial class ServerDbManager
{
    public Task WipeNCMapAsync()
    {
        DbWriteOpsMetric.Inc();
        return RunDbCommand(() => _db.WipeNCMapAsync());
    }

    public Task WipeNCPlayersAsync()
    {
        DbWriteOpsMetric.Inc();
        return RunDbCommand(() => _db.WipeNCPlayersAsync());
    }
}

public abstract partial class ServerDbBase
{
    private const string NCWorldOwnerType = "world";
    private const string NCCharacterOwnerType = "character";
    private const string NCSnapshotMetadataSection = "system-metadata";

    /// <summary>Aggregates of the Living City registries that hold per-character state.</summary>
    private static readonly string[] NCCharacterAggregateTypes =
    [
        "living-city.police-wanted",
        "living-city.police-fine",
        "living-city.humanity",
    ];

    public async Task WipeNCMapAsync()
    {
        await using var db = await GetDb();
        await db.DbContext.NCRoundSnapshotSections
            .Where(section => section.OwnerType == NCWorldOwnerType &&
                              section.SectionType != NCSnapshotMetadataSection)
            .ExecuteDeleteAsync();
    }

    public async Task WipeNCPlayersAsync()
    {
        await using var db = await GetDb();
        var context = db.DbContext;
        await using var transaction = await context.Database.BeginTransactionAsync();

        await context.NCRoundSnapshotSections
            .Where(section => section.OwnerType == NCCharacterOwnerType)
            .ExecuteDeleteAsync();

        // Every lease ends; the next key version keeps the cards of the old tenants out.
        await context.NCProperties.ExecuteUpdateAsync(setters => setters
            .SetProperty(property => property.TenantProfileId, (int?) null)
            .SetProperty(property => property.PaidUntil, 0L)
            .SetProperty(property => property.IsHome, false)
            .SetProperty(property => property.ResalePrice, (long?) null)
            .SetProperty(property => property.ResaleSeller, (string?) null)
            .SetProperty(property => property.ResaleBuyer, (string?) null)
            .SetProperty(property => property.KeyVersion, property => property.KeyVersion + 1));

        await context.NCPoliceFineEvents.ExecuteDeleteAsync();
        await context.NCPoliceFines.ExecuteDeleteAsync();
        await context.NCPoliceWarrants.ExecuteDeleteAsync();
        await context.NCPoliceCaseEntries.ExecuteDeleteAsync();
        await context.NCPoliceCaseSubjects.ExecuteDeleteAsync();
        await context.NCPoliceCases.ExecuteDeleteAsync();
        await context.NCPoliceRecordEvents.ExecuteDeleteAsync();
        await context.NCPoliceRecords.ExecuteDeleteAsync();

        await context.NCOutboxMessages
            .Where(message => context.NCEventJournal.Any(entry =>
                entry.EventId == message.EventId && NCCharacterAggregateTypes.Contains(entry.AggregateType)))
            .ExecuteDeleteAsync();
        await context.NCEventJournal
            .Where(entry => NCCharacterAggregateTypes.Contains(entry.AggregateType))
            .ExecuteDeleteAsync();
        await context.NCAggregateSnapshots
            .Where(snapshot => NCCharacterAggregateTypes.Contains(snapshot.AggregateType))
            .ExecuteDeleteAsync();

        // A preference without profiles is invalid, so the whole preference goes; the loader makes a fresh one with a
        // default character the next time each player connects. Profiles and every table keyed by them cascade.
        await context.Preference.ExecuteDeleteAsync();

        await transaction.CommitAsync();
    }
}
