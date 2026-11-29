// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using System.Security.Cryptography;
using System.Text;
using Content.Shared._NC.Persistence.Time;

namespace Content.Server._NC.Persistence.RoundSnapshot;

/// <summary>
/// Immutable section captured from one domain at the common end-of-round boundary.
/// </summary>
public sealed record NCRoundSnapshotSectionCapture(
    string SectionType,
    string OwnerType,
    string OwnerId,
    int ChunkIndex,
    int FormatVersion,
    int EntityCount,
    string Payload,
    string Checksum);

/// <summary>
/// One owner, or one section type of one owner, whose state could not be captured this round.
/// </summary>
public sealed record NCRoundSnapshotFailedSection(string OwnerType, string OwnerId, string? SectionType);

/// <summary>
/// Synchronous collection event. Providers must read ECS state here and add immutable payloads only;
/// the coordinator owns the single database write performed after all handlers return.
/// A provider that cannot capture one owner or one of its sections reports it with <see cref="FailOwner"/> or
/// <see cref="FailSection"/>: that part keeps its state from the previous committed snapshot while the rest of the
/// world is written. <see cref="Fail"/> is reserved for errors that make the whole snapshot untrustworthy.
/// </summary>
public sealed class NCRoundSnapshotCaptureEvent(
    Guid snapshotId,
    NCSessionEpoch epoch,
    NCActiveWorldTime activeWorldTime) : EntityEventArgs
{
    private readonly List<NCRoundSnapshotSectionCapture> _sections = [];
    private readonly List<string> _errors = [];
    private readonly HashSet<(string SectionType, string OwnerType, string OwnerId, int ChunkIndex)> _keys = [];
    private readonly HashSet<int> _deletedCharacterIds = [];
    private readonly List<NCRoundSnapshotFailedSection> _failedSections = [];
    private readonly List<string> _sectionErrors = [];

    public Guid SnapshotId { get; } = snapshotId;
    public NCSessionEpoch Epoch { get; } = epoch;
    public NCActiveWorldTime ActiveWorldTime { get; } = activeWorldTime;
    public IReadOnlyList<NCRoundSnapshotSectionCapture> Sections => _sections;
    public IReadOnlyList<string> Errors => _errors;
    public IReadOnlySet<int> DeletedCharacterIds => _deletedCharacterIds;
    public IReadOnlyList<NCRoundSnapshotFailedSection> FailedSections => _failedSections;
    public IReadOnlyList<string> SectionErrors => _sectionErrors;

    /// <summary>
    /// Marks a profile for deletion in the same transaction that publishes this snapshot.
    /// </summary>
    public void DeleteCharacter(int characterId)
    {
        if (characterId <= 0)
        {
            Fail($"Invalid deleted character ID {characterId}.");
            return;
        }

        _deletedCharacterIds.Add(characterId);
    }

    public bool TryAddSection(
        string sectionType,
        string ownerType,
        string ownerId,
        int formatVersion,
        int entityCount,
        string payload,
        int chunkIndex = 0)
    {
        if (string.IsNullOrWhiteSpace(sectionType) || sectionType.Length > 64 ||
            string.IsNullOrWhiteSpace(ownerType) || ownerType.Length > 64 ||
            string.IsNullOrWhiteSpace(ownerId) || ownerId.Length > 128 ||
            formatVersion <= 0 || entityCount < 0 || chunkIndex < 0 ||
            !_keys.Add((sectionType, ownerType, ownerId, chunkIndex)))
        {
            Fail($"Invalid or duplicate snapshot section {sectionType}/{ownerType}/{ownerId}/{chunkIndex}.");
            return false;
        }

        // A failed part is carried from the previous snapshot as a whole and never mixed with fresh chunks.
        if (IsFailed(sectionType, ownerType, ownerId))
            return false;

        _sections.Add(new NCRoundSnapshotSectionCapture(
            sectionType,
            ownerType,
            ownerId,
            chunkIndex,
            formatVersion,
            entityCount,
            payload,
            Hash(payload)));
        return true;
    }

    public void Fail(string error)
    {
        if (!string.IsNullOrWhiteSpace(error))
            _errors.Add(error);
    }

    /// <summary>
    /// Keeps every section of one owner from the previous committed snapshot. Use it when the owner's sections
    /// depend on each other, such as a character's body and belongings, so old and new state never mix.
    /// </summary>
    public void FailOwner(string ownerType, string ownerId, string error)
    {
        AddFailure(new NCRoundSnapshotFailedSection(ownerType, ownerId, null), error);
    }

    /// <summary>
    /// Keeps one section type of one owner, every chunk of it, from the previous committed snapshot.
    /// </summary>
    public void FailSection(string sectionType, string ownerType, string ownerId, string error)
    {
        AddFailure(new NCRoundSnapshotFailedSection(ownerType, ownerId, sectionType), error);
    }

    private void AddFailure(NCRoundSnapshotFailedSection failure, string error)
    {
        if (string.IsNullOrWhiteSpace(failure.OwnerType) || failure.OwnerType.Length > 64 ||
            string.IsNullOrWhiteSpace(failure.OwnerId) || failure.OwnerId.Length > 128 ||
            failure.SectionType is { } type && (string.IsNullOrWhiteSpace(type) || type.Length > 64))
        {
            Fail($"Invalid failed snapshot section {failure.SectionType}/{failure.OwnerType}/{failure.OwnerId}: {error}");
            return;
        }

        _sectionErrors.Add(error);
        if (!_failedSections.Contains(failure))
            _failedSections.Add(failure);
        _sections.RemoveAll(section => Matches(failure, section.SectionType, section.OwnerType, section.OwnerId));
    }

    private bool IsFailed(string sectionType, string ownerType, string ownerId)
    {
        foreach (var failure in _failedSections)
        {
            if (Matches(failure, sectionType, ownerType, ownerId))
                return true;
        }

        return false;
    }

    private static bool Matches(NCRoundSnapshotFailedSection failure, string sectionType, string ownerType, string ownerId)
    {
        return failure.OwnerType == ownerType && failure.OwnerId == ownerId &&
               (failure.SectionType == null || failure.SectionType == sectionType);
    }

    public static string Hash(string value) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}

/// <summary>
/// Raised on the main thread after the snapshot and its character deletions are committed.
/// Consumers may register cache refreshes that must finish before round teardown continues.
/// </summary>
public sealed class NCRoundSnapshotCommittedEvent(
    Guid snapshotId,
    IReadOnlySet<int> deletedCharacterIds) : EntityEventArgs
{
    private readonly List<Task> _pending = [];

    public Guid SnapshotId { get; } = snapshotId;
    public IReadOnlySet<int> DeletedCharacterIds { get; } = deletedCharacterIds;
    public IReadOnlyList<Task> Pending => _pending;

    public void AddPending(Task task) => _pending.Add(task);
}

public enum NCRoundSnapshotCoordinatorState : byte
{
    Idle,
    Capturing,
    Writing,
    Committed,
    Failed,
}
