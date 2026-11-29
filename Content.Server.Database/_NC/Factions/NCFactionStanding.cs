// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Content.Server.Database;

/// <summary>
/// What one character did to one faction: the change from their starting standing, which fades back toward it as
/// active world time passes since <see cref="UpdatedTicks"/>.
/// </summary>
[Table("nc_faction_standing")]
[PrimaryKey(nameof(ProfileId), nameof(Faction))]
public sealed class NCFactionStanding
{
    public int ProfileId { get; set; }

    [MaxLength(64)]
    public string Faction { get; set; } = string.Empty;

    public int Value { get; set; }

    /// <summary>Active world time of the last change, in ticks.</summary>
    public long UpdatedTicks { get; set; }
}

public abstract partial class ServerDbContext
{
    public DbSet<NCFactionStanding> NCFactionStandings => Set<NCFactionStanding>();

    private static void ConfigureNCFactionModels(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<NCFactionStanding>()
            .HasOne<Profile>()
            .WithMany()
            .HasForeignKey(standing => standing.ProfileId)
            .HasConstraintName("FK_nc_faction_standing_profile_profile_id")
            .OnDelete(DeleteBehavior.Cascade);
    }
}
