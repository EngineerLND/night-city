// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using Content.Shared._NC.Fixers;
using Content.Shared._NC.Fixers.Story;
using Robust.Shared.Prototypes;

namespace Content.Server._NC.Fixers;

public enum NCFixerMissionOutcome : byte
{
    Taken,
    Completed,
    Failed,
}

/// <summary>
/// Raised (broadcast) when a character takes, completes or fails a fixer mission: once for the leader who took
/// it and once for every crew member.
/// </summary>
public sealed class NCFixerMissionEvent(
    int profileId,
    ProtoId<NCFixerPrototype> fixer,
    ProtoId<NCFixerMissionPrototype> mission,
    NCFixerMissionOutcome outcome,
    long reward,
    bool leader = true) : EntityEventArgs
{
    /// <summary>The character took the job itself rather than working it in someone else's crew.</summary>
    public readonly bool Leader = leader;

    public readonly int ProfileId = profileId;
    public readonly ProtoId<NCFixerPrototype> Fixer = fixer;
    public readonly ProtoId<NCFixerMissionPrototype> Mission = mission;
    public readonly NCFixerMissionOutcome Outcome = outcome;
    public readonly long Reward = reward;
}

/// <summary>
/// Raised (broadcast) while a fixer window is built for one user, so stories can add the chapters this fixer
/// can give that character now.
/// </summary>
public sealed class NCFixerCollectStoryOffersEvent(ProtoId<NCFixerPrototype> fixer, EntityUid user) : EntityEventArgs
{
    public readonly ProtoId<NCFixerPrototype> Fixer = fixer;
    public readonly EntityUid User = user;
    public readonly List<NCFixerStoryOffer> Offers = new();
}

/// <summary>Raised when a player opens a fixer's window, after the window has its state.</summary>
public sealed class NCFixerOpenedEvent(Entity<NCFixerComponent> fixer, EntityUid user) : EntityEventArgs
{
    public readonly Entity<NCFixerComponent> Fixer = fixer;
    public readonly EntityUid User = user;
}
