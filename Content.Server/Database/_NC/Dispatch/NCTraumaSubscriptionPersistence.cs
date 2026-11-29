// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace Content.Server.Database;

/// <summary>A stored Trauma plan and the active world time its paid period runs until.</summary>
public sealed record NCTraumaSubscriptionData(string PlanId, long PaidUntil);

public partial interface IServerDbManager
{
    Task<NCTraumaSubscriptionData?> GetNCTraumaSubscriptionAsync(int profileId);

    /// <summary>Stores the character's plan; null ends the subscription.</summary>
    Task SetNCTraumaSubscriptionAsync(int profileId, string? planId, long paidUntil);
}

public sealed partial class ServerDbManager
{
    public Task<NCTraumaSubscriptionData?> GetNCTraumaSubscriptionAsync(int profileId)
    {
        DbReadOpsMetric.Inc();
        return RunDbCommand(() => _db.GetNCTraumaSubscriptionAsync(profileId));
    }

    public Task SetNCTraumaSubscriptionAsync(int profileId, string? planId, long paidUntil)
    {
        DbWriteOpsMetric.Inc();
        return RunDbCommand(() => _db.SetNCTraumaSubscriptionAsync(profileId, planId, paidUntil));
    }
}

public abstract partial class ServerDbBase
{
    public async Task<NCTraumaSubscriptionData?> GetNCTraumaSubscriptionAsync(int profileId)
    {
        await using var db = await GetDb();
        var row = await db.DbContext.NCTraumaSubscriptions.AsNoTracking()
            .SingleOrDefaultAsync(subscription => subscription.ProfileId == profileId);
        return row == null ? null : new NCTraumaSubscriptionData(row.PlanId, row.PaidUntil);
    }

    public async Task SetNCTraumaSubscriptionAsync(int profileId, string? planId, long paidUntil)
    {
        await using var db = await GetDb();
        var row = await db.DbContext.NCTraumaSubscriptions.SingleOrDefaultAsync(s => s.ProfileId == profileId);
        if (planId == null)
        {
            if (row == null)
                return;

            db.DbContext.NCTraumaSubscriptions.Remove(row);
        }
        else if (row == null)
        {
            if (!await db.DbContext.Profile.AnyAsync(profile => profile.Id == profileId))
                return;

            db.DbContext.NCTraumaSubscriptions.Add(new NCTraumaSubscription
            {
                ProfileId = profileId,
                PlanId = planId,
                PaidUntil = paidUntil,
            });
        }
        else
        {
            row.PlanId = planId;
            row.PaidUntil = paidUntil;
        }

        await db.DbContext.SaveChangesAsync();
    }
}
