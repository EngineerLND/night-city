// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace Content.Server.Database;

public partial interface IServerDbManager
{
    /// <summary>The character's story document, or null when it has none yet.</summary>
    Task<string?> GetNCStoryStateAsync(int profileId);

    Task SetNCStoryStateAsync(int profileId, string payload);
}

public sealed partial class ServerDbManager
{
    public Task<string?> GetNCStoryStateAsync(int profileId)
    {
        DbReadOpsMetric.Inc();
        return RunDbCommand(() => _db.GetNCStoryStateAsync(profileId));
    }

    public Task SetNCStoryStateAsync(int profileId, string payload)
    {
        DbWriteOpsMetric.Inc();
        return RunDbCommand(() => _db.SetNCStoryStateAsync(profileId, payload));
    }
}

public abstract partial class ServerDbBase
{
    public async Task<string?> GetNCStoryStateAsync(int profileId)
    {
        await using var db = await GetDb();
        var row = await db.DbContext.NCStoryStates.AsNoTracking()
            .SingleOrDefaultAsync(value => value.ProfileId == profileId);
        return row?.Payload;
    }

    public async Task SetNCStoryStateAsync(int profileId, string payload)
    {
        await using var db = await GetDb();
        var row = await db.DbContext.NCStoryStates.SingleOrDefaultAsync(value => value.ProfileId == profileId);
        if (row == null)
        {
            // A character deleted meanwhile keeps nothing.
            if (!await db.DbContext.Profile.AnyAsync(profile => profile.Id == profileId))
                return;

            db.DbContext.NCStoryStates.Add(new NCStoryState { ProfileId = profileId, Payload = payload });
        }
        else
        {
            row.Payload = payload;
        }

        await db.DbContext.SaveChangesAsync();
    }
}
