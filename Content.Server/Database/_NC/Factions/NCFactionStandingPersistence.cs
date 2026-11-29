// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace Content.Server.Database;

public sealed record NCFactionStandingRecord(string Faction, int Value, long UpdatedTicks);

public partial interface IServerDbManager
{
    Task<List<NCFactionStandingRecord>> GetNCFactionStandingsAsync(int profileId);
    Task SetNCFactionStandingAsync(int profileId, string faction, int value, long updatedTicks);
}

public sealed partial class ServerDbManager
{
    public Task<List<NCFactionStandingRecord>> GetNCFactionStandingsAsync(int profileId)
    {
        DbReadOpsMetric.Inc();
        return RunDbCommand(() => _db.GetNCFactionStandingsAsync(profileId));
    }

    public Task SetNCFactionStandingAsync(int profileId, string faction, int value, long updatedTicks)
    {
        DbWriteOpsMetric.Inc();
        return RunDbCommand(() => _db.SetNCFactionStandingAsync(profileId, faction, value, updatedTicks));
    }
}

public abstract partial class ServerDbBase
{
    public async Task<List<NCFactionStandingRecord>> GetNCFactionStandingsAsync(int profileId)
    {
        await using var db = await GetDb();
        return await db.DbContext.NCFactionStandings.AsNoTracking()
            .Where(row => row.ProfileId == profileId)
            .Select(row => new NCFactionStandingRecord(row.Faction, row.Value, row.UpdatedTicks))
            .ToListAsync();
    }

    public async Task SetNCFactionStandingAsync(int profileId, string faction, int value, long updatedTicks)
    {
        await using var db = await GetDb();
        var row = await db.DbContext.NCFactionStandings
            .SingleOrDefaultAsync(r => r.ProfileId == profileId && r.Faction == faction);
        if (row == null)
        {
            if (!await db.DbContext.Profile.AnyAsync(profile => profile.Id == profileId))
                return;

            db.DbContext.NCFactionStandings.Add(new NCFactionStanding
            {
                ProfileId = profileId,
                Faction = faction,
                Value = value,
                UpdatedTicks = updatedTicks,
            });
        }
        else
        {
            row.Value = value;
            row.UpdatedTicks = updatedTicks;
        }

        await db.DbContext.SaveChangesAsync();
    }
}
