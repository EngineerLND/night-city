// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Content.Server.Database;

/// <summary>Street reputation of one character, shared by every fixer.</summary>
[Table("nc_street_reputation")]
public sealed class NCStreetReputation
{
    [Key]
    public int ProfileId { get; set; }

    public int Value { get; set; }
}

/// <summary>Story progress and story flags of one character, as one versioned JSON document.</summary>
[Table("nc_story_state")]
public sealed class NCStoryState
{
    [Key]
    public int ProfileId { get; set; }

    public string Payload { get; set; } = string.Empty;
}

public abstract partial class ServerDbContext
{
    public DbSet<NCStreetReputation> NCStreetReputations => Set<NCStreetReputation>();
    public DbSet<NCStoryState> NCStoryStates => Set<NCStoryState>();

    private static void ConfigureNCFixerModels(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<NCStreetReputation>()
            .HasOne<Profile>()
            .WithOne()
            .HasForeignKey<NCStreetReputation>(reputation => reputation.ProfileId)
            .HasConstraintName("FK_nc_street_reputation_profile_profile_id")
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<NCStoryState>()
            .HasOne<Profile>()
            .WithOne()
            .HasForeignKey<NCStoryState>(state => state.ProfileId)
            .HasConstraintName("FK_nc_story_state_profile_profile_id")
            .OnDelete(DeleteBehavior.Cascade);
    }
}
