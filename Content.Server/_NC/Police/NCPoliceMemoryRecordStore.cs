// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Linq;
using System.Threading.Tasks;
using Content.Server.Database;
using Content.Shared._NC.Identity;
using Content.Shared.Database._NC.Police;

namespace Content.Server._NC.Police;

/// <summary>
/// The NCPD records of one round, kept in memory while persistence is off. It mirrors the database store method for
/// method (validation, the journal entries each change writes, ordering, limits and the failures that return null)
/// so the terminal behaves the same; only the character names still come from the database, because profiles are
/// not police state. Ids count up from one each round.
/// </summary>
public sealed class NCPoliceMemoryRecordStore(IServerDbManager database) : INCPoliceRecordStore
{
    // The database implementation caps every page the same way; the console limits are clamped into these.
    private const int MaxSearchResults = 100;
    private const int MaxHistory = 200;
    private const int MaxCases = 100;
    private const int MaxCaseEntries = 200;
    private const int MaxWarrants = 100;

    // A name lookup can resume on another thread while a console refresh reads, so every touch of the rows locks.
    private readonly object _lock = new();
    private readonly Dictionary<NCCharacterId, MemoryRecord> _records = new();
    private readonly Dictionary<long, MemoryCase> _cases = new();
    private readonly Dictionary<long, NCPoliceWarrantData> _warrants = new();
    private long _nextEventId = 1;
    private long _nextCaseId = 1;
    private long _nextEntryId = 1;
    private long _nextWarrantId = 1;

    /// <summary>Forgets every record, case and warrant, as at the start of a round without persistence.</summary>
    public void Clear()
    {
        lock (_lock)
        {
            _records.Clear();
            _cases.Clear();
            _warrants.Clear();
            _nextEventId = 1;
            _nextCaseId = 1;
            _nextEntryId = 1;
            _nextWarrantId = 1;
        }
    }

    public async Task<IReadOnlyList<NCPoliceRecordData>> SearchRecordsAsync(string query, int limit)
    {
        var profiles = await database.SearchNCPoliceCharactersAsync(query, limit);
        lock (_lock)
        {
            return profiles
                .Select(profile => ToData(profile, _records.GetValueOrDefault(profile.CharacterId)))
                .ToList();
        }
    }

    public async Task<NCPoliceRecordData?> GetRecordAsync(NCCharacterId characterId)
    {
        if (!characterId.IsValid)
            return null;

        var profile = await database.GetNCCharacterPartyProjectionAsync(characterId);
        if (profile == null)
            return null;

        lock (_lock)
        {
            return ToData(profile, _records.GetValueOrDefault(characterId));
        }
    }

    public Task<IReadOnlyList<NCPoliceRecordEventData>> GetRecordHistoryAsync(NCCharacterId characterId, int limit)
    {
        if (!characterId.IsValid)
            return Task.FromResult<IReadOnlyList<NCPoliceRecordEventData>>(Array.Empty<NCPoliceRecordEventData>());

        lock (_lock)
        {
            IReadOnlyList<NCPoliceRecordEventData> history = _records.TryGetValue(characterId, out var record)
                ? record.Events
                    .OrderByDescending(value => value.CreatedAt)
                    .ThenByDescending(value => value.Id)
                    .Take(Math.Clamp(limit, 1, MaxHistory))
                    .ToList()
                : Array.Empty<NCPoliceRecordEventData>();
            return Task.FromResult(history);
        }
    }

    public async Task<NCPoliceRecordData?> SetStatusAsync(
        NCCharacterId characterId,
        NCPoliceOperationalStatus status,
        string? reason,
        NCCharacterId? actorCharacterId,
        string actorName,
        NCPoliceRecordEventType eventType = NCPoliceRecordEventType.StatusChanged)
    {
        if (!characterId.IsValid)
            return null;

        var normalizedReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        var normalizedActor = actorName.Trim();
        if (normalizedReason?.Length > 256 || normalizedActor.Length is < 1 or > 128)
            return null;

        var profile = await database.GetNCCharacterPartyProjectionAsync(characterId);
        if (profile == null)
            return null;

        lock (_lock)
        {
            _records.TryGetValue(characterId, out var record);
            var previousStatus = record?.Status ?? NCPoliceOperationalStatus.None;

            // Setting what is already there writes no journal entry, as in the database.
            if (record != null && record.Status == status && record.Reason == normalizedReason)
                return ToData(profile, record);

            if (record == null)
            {
                record = new MemoryRecord();
                _records[characterId] = record;
            }

            var now = DateTime.UtcNow;
            record.Status = status;
            record.Reason = normalizedReason;
            record.UpdatedByProfileId = actorCharacterId is { IsValid: true } actor ? actor.Value : null;
            record.UpdatedByName = normalizedActor;
            record.UpdatedAt = now;
            record.Events.Add(new NCPoliceRecordEventData(
                _nextEventId++,
                characterId,
                eventType,
                previousStatus,
                status,
                normalizedReason,
                record.UpdatedByProfileId,
                normalizedActor,
                now));
            return ToData(profile, record);
        }
    }

    public Task<IReadOnlyList<NCPoliceCaseData>> GetCasesAsync(int limit)
    {
        lock (_lock)
        {
            // Like the database list, the case list carries subjects but no journal.
            IReadOnlyList<NCPoliceCaseData> cases = _cases.Values
                .OrderByDescending(value => value.UpdatedAt)
                .ThenByDescending(value => value.Id)
                .Take(Math.Clamp(limit, 1, MaxCases))
                .Select(value => ToCaseData(value, 0))
                .ToList();
            return Task.FromResult(cases);
        }
    }

    public Task<NCPoliceCaseData?> GetCaseAsync(long caseId, int entryLimit)
    {
        lock (_lock)
        {
            return Task.FromResult(GetCase(caseId, Math.Clamp(entryLimit, 1, MaxCaseEntries)));
        }
    }

    public async Task<NCPoliceCaseData?> CreateCaseAsync(
        string title,
        string summary,
        NCCharacterId initialSubject,
        NCCharacterId actorCharacterId,
        string actorName)
    {
        var normalizedTitle = title.Trim();
        var normalizedSummary = summary.Trim();
        var normalizedActor = actorName.Trim();
        if (!initialSubject.IsValid || !actorCharacterId.IsValid || normalizedTitle.Length is < 1 or > 128 ||
            normalizedSummary.Length is < 1 or > 1024 || normalizedActor.Length is < 1 or > 128)
            return null;

        var subject = await database.GetNCCharacterPartyProjectionAsync(initialSubject);
        if (subject == null)
            return null;

        lock (_lock)
        {
            var now = DateTime.UtcNow;
            var policeCase = new MemoryCase
            {
                Id = _nextCaseId++,
                Title = normalizedTitle,
                Summary = normalizedSummary,
                Status = NCPoliceCaseStatus.Open,
                CreatedByName = normalizedActor,
                CreatedAt = now,
                UpdatedAt = now,
            };
            // Opening a case adds its first subject without a journal entry, as in the database.
            policeCase.Subjects.Add(new NCPoliceCaseSubjectData(
                subject.CharacterId, subject.DisplayName, NCPoliceCaseSubjectRole.PersonOfInterest));
            _cases[policeCase.Id] = policeCase;
            return ToCaseData(policeCase, 0);
        }
    }

    public async Task<NCPoliceCaseData?> AddCaseSubjectAsync(
        long caseId,
        NCCharacterId subjectId,
        NCPoliceCaseSubjectRole role,
        NCCharacterId actorCharacterId,
        string actorName)
    {
        if (caseId <= 0 || !subjectId.IsValid || !actorCharacterId.IsValid || !Enum.IsDefined(role))
            return null;

        var normalizedActor = actorName.Trim();
        if (normalizedActor.Length is < 1 or > 128)
            return null;

        var subject = await database.GetNCCharacterPartyProjectionAsync(subjectId);
        lock (_lock)
        {
            if (!_cases.TryGetValue(caseId, out var policeCase) || subject == null ||
                policeCase.Status == NCPoliceCaseStatus.Archived)
                return null;

            // A subject already on the case only changes role, and keeps its place in the list.
            var existing = policeCase.Subjects.FindIndex(value => value.CharacterId == subject.CharacterId);
            if (existing >= 0)
                policeCase.Subjects[existing] = policeCase.Subjects[existing] with { Role = role };
            else
                policeCase.Subjects.Add(new NCPoliceCaseSubjectData(subject.CharacterId, subject.DisplayName, role));

            var now = DateTime.UtcNow;
            policeCase.UpdatedAt = now;
            policeCase.Entries.Add(new NCPoliceCaseEntryData(
                _nextEntryId++,
                NCPoliceCaseEntryType.SubjectAdded,
                string.Empty,
                null,
                null,
                subject.CharacterId,
                subject.DisplayName,
                role,
                normalizedActor,
                now));
            return GetCase(caseId, MaxCaseEntries);
        }
    }

    public Task<NCPoliceCaseData?> AddCaseEntryAsync(
        long caseId,
        string text,
        NCCharacterId actorCharacterId,
        string actorName)
    {
        var normalizedText = text.Trim();
        var normalizedActor = actorName.Trim();
        if (caseId <= 0 || !actorCharacterId.IsValid || normalizedText.Length is < 1 or > 1024 ||
            normalizedActor.Length is < 1 or > 128)
            return Task.FromResult<NCPoliceCaseData?>(null);

        lock (_lock)
        {
            if (!_cases.TryGetValue(caseId, out var policeCase) || policeCase.Status == NCPoliceCaseStatus.Archived)
                return Task.FromResult<NCPoliceCaseData?>(null);

            var now = DateTime.UtcNow;
            policeCase.UpdatedAt = now;
            policeCase.Entries.Add(new NCPoliceCaseEntryData(
                _nextEntryId++,
                NCPoliceCaseEntryType.Report,
                normalizedText,
                null,
                null,
                null,
                null,
                null,
                normalizedActor,
                now));
            return Task.FromResult(GetCase(caseId, MaxCaseEntries));
        }
    }

    public Task<NCPoliceCaseData?> SetCaseStatusAsync(
        long caseId,
        NCPoliceCaseStatus status,
        string reason,
        NCCharacterId actorCharacterId,
        string actorName)
    {
        var normalizedReason = reason.Trim();
        var normalizedActor = actorName.Trim();
        if (caseId <= 0 || !actorCharacterId.IsValid || !Enum.IsDefined(status) ||
            normalizedReason.Length is < 1 or > 1024 || normalizedActor.Length is < 1 or > 128)
            return Task.FromResult<NCPoliceCaseData?>(null);

        lock (_lock)
        {
            if (!_cases.TryGetValue(caseId, out var policeCase) || policeCase.Status == status ||
                policeCase.Status == NCPoliceCaseStatus.Archived)
                return Task.FromResult<NCPoliceCaseData?>(null);

            var previous = policeCase.Status;
            var now = DateTime.UtcNow;
            policeCase.Status = status;
            policeCase.UpdatedAt = now;
            policeCase.Entries.Add(new NCPoliceCaseEntryData(
                _nextEntryId++,
                NCPoliceCaseEntryType.StatusChanged,
                normalizedReason,
                previous,
                status,
                null,
                null,
                null,
                normalizedActor,
                now));
            return Task.FromResult(GetCase(caseId, MaxCaseEntries));
        }
    }

    public Task<IReadOnlyList<NCPoliceWarrantData>> GetWarrantsAsync(int limit)
    {
        lock (_lock)
        {
            // Active warrants first, then the newest.
            IReadOnlyList<NCPoliceWarrantData> warrants = _warrants.Values
                .OrderBy(value => value.Status == NCPoliceWarrantStatus.Active ? 0 : 1)
                .ThenByDescending(value => value.IssuedAt)
                .ThenByDescending(value => value.Id)
                .Take(Math.Clamp(limit, 1, MaxWarrants))
                .ToList();
            return Task.FromResult(warrants);
        }
    }

    public async Task<NCPoliceWarrantData?> CreateWarrantAsync(
        NCCharacterId target,
        long? caseId,
        NCPoliceWarrantType type,
        string reason,
        NCCharacterId actorCharacterId,
        string actorName)
    {
        var normalizedReason = reason.Trim();
        var normalizedActor = actorName.Trim();
        if (!target.IsValid || !actorCharacterId.IsValid || !Enum.IsDefined(type) ||
            normalizedReason.Length is < 1 or > 512 || normalizedActor.Length is < 1 or > 128)
            return null;

        var targetProfile = await database.GetNCCharacterPartyProjectionAsync(target);
        lock (_lock)
        {
            if (targetProfile == null || caseId is > 0 && !_cases.ContainsKey(caseId.Value))
                return null;

            // A case id that is not positive means no case, as in the database.
            var warrant = new NCPoliceWarrantData(
                _nextWarrantId++,
                caseId is > 0 ? caseId : null,
                target,
                targetProfile.DisplayName,
                type,
                NCPoliceWarrantStatus.Active,
                normalizedReason,
                normalizedActor,
                DateTime.UtcNow,
                null,
                null,
                null);
            _warrants[warrant.Id] = warrant;
            return warrant;
        }
    }

    public Task<NCPoliceWarrantData?> ResolveWarrantAsync(
        long warrantId,
        NCPoliceWarrantStatus status,
        string reason,
        NCCharacterId actorCharacterId,
        string actorName)
    {
        var normalizedReason = reason.Trim();
        var normalizedActor = actorName.Trim();
        if (warrantId <= 0 || status == NCPoliceWarrantStatus.Active || !Enum.IsDefined(status) ||
            !actorCharacterId.IsValid || normalizedReason.Length is < 1 or > 512 ||
            normalizedActor.Length is < 1 or > 128)
            return Task.FromResult<NCPoliceWarrantData?>(null);

        lock (_lock)
        {
            if (!_warrants.TryGetValue(warrantId, out var warrant) || warrant.Status != NCPoliceWarrantStatus.Active)
                return Task.FromResult<NCPoliceWarrantData?>(null);

            var resolved = warrant with
            {
                Status = status,
                ResolvedByName = normalizedActor,
                ResolutionReason = normalizedReason,
                ResolvedAt = DateTime.UtcNow,
            };
            _warrants[warrantId] = resolved;
            return Task.FromResult<NCPoliceWarrantData?>(resolved);
        }
    }

    /// <summary>A case with its newest journal entries; the caller holds the lock and has clamped the limit.</summary>
    private NCPoliceCaseData? GetCase(long caseId, int entryLimit)
    {
        return caseId > 0 && _cases.TryGetValue(caseId, out var policeCase)
            ? ToCaseData(policeCase, entryLimit)
            : null;
    }

    private static NCPoliceRecordData ToData(NCCharacterPartyProjection profile, MemoryRecord? record)
    {
        return new NCPoliceRecordData(
            profile.CharacterId,
            profile.DisplayName,
            record?.Status ?? NCPoliceOperationalStatus.None,
            record?.Reason,
            record?.UpdatedByProfileId,
            record?.UpdatedByName ?? string.Empty,
            record?.UpdatedAt);
    }

    private static NCPoliceCaseData ToCaseData(MemoryCase value, int entryLimit)
    {
        // Copies, so a later change to the case never shows through data already handed out.
        return new NCPoliceCaseData(
            value.Id,
            value.Title,
            value.Summary,
            value.Status,
            value.CreatedByName,
            value.CreatedAt,
            value.UpdatedAt,
            value.Subjects.ToList(),
            value.Entries
                .OrderByDescending(entry => entry.CreatedAt)
                .ThenByDescending(entry => entry.Id)
                .Take(entryLimit)
                .ToList());
    }

    private sealed class MemoryRecord
    {
        public NCPoliceOperationalStatus Status;
        public string? Reason;
        public int? UpdatedByProfileId;
        public string UpdatedByName = string.Empty;
        public DateTime UpdatedAt;
        public readonly List<NCPoliceRecordEventData> Events = new();
    }

    private sealed class MemoryCase
    {
        public long Id;
        public string Title = string.Empty;
        public string Summary = string.Empty;
        public NCPoliceCaseStatus Status;
        public string CreatedByName = string.Empty;
        public DateTime CreatedAt;
        public DateTime UpdatedAt;
        public readonly List<NCPoliceCaseSubjectData> Subjects = new();
        public readonly List<NCPoliceCaseEntryData> Entries = new();
    }
}
