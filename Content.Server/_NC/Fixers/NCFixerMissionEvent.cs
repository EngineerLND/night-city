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

/// <summary>Raised (broadcast) when a character takes, completes or fails a fixer mission.</summary>
public sealed class NCFixerMissionEvent(
    int profileId,
    ProtoId<NCFixerPrototype> fixer,
    ProtoId<NCFixerMissionPrototype> mission,
    NCFixerMissionOutcome outcome,
    long reward) : EntityEventArgs
{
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
