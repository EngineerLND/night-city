// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Threading.Tasks;
using Content.Server.Database;
using Content.Shared._NC.Identity;
using Content.Shared.Database._NC.Police;

namespace Content.Server._NC.Police;

/// <summary>
/// Where the NCPD records terminal keeps dossiers, cases and warrants. The records system picks the database store
/// while persistence is on and the in-memory one while it is off, so the terminal works the same way in both modes.
/// Every method has the semantics of the matching <see cref="IServerDbManager"/> police method.
/// </summary>
public interface INCPoliceRecordStore
{
    Task<IReadOnlyList<NCPoliceRecordData>> SearchRecordsAsync(string query, int limit);
    Task<NCPoliceRecordData?> GetRecordAsync(NCCharacterId characterId);
    Task<IReadOnlyList<NCPoliceRecordEventData>> GetRecordHistoryAsync(NCCharacterId characterId, int limit);

    Task<NCPoliceRecordData?> SetStatusAsync(
        NCCharacterId characterId,
        NCPoliceOperationalStatus status,
        string? reason,
        NCCharacterId? actorCharacterId,
        string actorName,
        NCPoliceRecordEventType eventType = NCPoliceRecordEventType.StatusChanged);

    Task<IReadOnlyList<NCPoliceCaseData>> GetCasesAsync(int limit);
    Task<NCPoliceCaseData?> GetCaseAsync(long caseId, int entryLimit);

    Task<NCPoliceCaseData?> CreateCaseAsync(
        string title,
        string summary,
        NCCharacterId initialSubject,
        NCCharacterId actorCharacterId,
        string actorName);

    Task<NCPoliceCaseData?> AddCaseSubjectAsync(
        long caseId,
        NCCharacterId subject,
        NCPoliceCaseSubjectRole role,
        NCCharacterId actorCharacterId,
        string actorName);

    Task<NCPoliceCaseData?> AddCaseEntryAsync(
        long caseId,
        string text,
        NCCharacterId actorCharacterId,
        string actorName);

    Task<NCPoliceCaseData?> SetCaseStatusAsync(
        long caseId,
        NCPoliceCaseStatus status,
        string reason,
        NCCharacterId actorCharacterId,
        string actorName);

    Task<IReadOnlyList<NCPoliceWarrantData>> GetWarrantsAsync(int limit);

    Task<NCPoliceWarrantData?> CreateWarrantAsync(
        NCCharacterId target,
        long? caseId,
        NCPoliceWarrantType type,
        string reason,
        NCCharacterId actorCharacterId,
        string actorName);

    Task<NCPoliceWarrantData?> ResolveWarrantAsync(
        long warrantId,
        NCPoliceWarrantStatus status,
        string reason,
        NCCharacterId actorCharacterId,
        string actorName);
}

/// <summary>The persistent store: forwards every call to the police tables of the server database.</summary>
public sealed class NCPoliceDatabaseRecordStore(IServerDbManager database) : INCPoliceRecordStore
{
    public Task<IReadOnlyList<NCPoliceRecordData>> SearchRecordsAsync(string query, int limit)
        => database.SearchNCPoliceRecordsAsync(query, limit);

    public Task<NCPoliceRecordData?> GetRecordAsync(NCCharacterId characterId)
        => database.GetNCPoliceRecordAsync(characterId);

    public Task<IReadOnlyList<NCPoliceRecordEventData>> GetRecordHistoryAsync(NCCharacterId characterId, int limit)
        => database.GetNCPoliceRecordHistoryAsync(characterId, limit);

    public Task<NCPoliceRecordData?> SetStatusAsync(
        NCCharacterId characterId,
        NCPoliceOperationalStatus status,
        string? reason,
        NCCharacterId? actorCharacterId,
        string actorName,
        NCPoliceRecordEventType eventType = NCPoliceRecordEventType.StatusChanged)
        => database.SetNCPoliceStatusAsync(characterId, status, reason, actorCharacterId, actorName, eventType);

    public Task<IReadOnlyList<NCPoliceCaseData>> GetCasesAsync(int limit)
        => database.GetNCPoliceCasesAsync(limit);

    public Task<NCPoliceCaseData?> GetCaseAsync(long caseId, int entryLimit)
        => database.GetNCPoliceCaseAsync(caseId, entryLimit);

    public Task<NCPoliceCaseData?> CreateCaseAsync(
        string title,
        string summary,
        NCCharacterId initialSubject,
        NCCharacterId actorCharacterId,
        string actorName)
        => database.CreateNCPoliceCaseAsync(title, summary, initialSubject, actorCharacterId, actorName);

    public Task<NCPoliceCaseData?> AddCaseSubjectAsync(
        long caseId,
        NCCharacterId subject,
        NCPoliceCaseSubjectRole role,
        NCCharacterId actorCharacterId,
        string actorName)
        => database.AddNCPoliceCaseSubjectAsync(caseId, subject, role, actorCharacterId, actorName);

    public Task<NCPoliceCaseData?> AddCaseEntryAsync(
        long caseId,
        string text,
        NCCharacterId actorCharacterId,
        string actorName)
        => database.AddNCPoliceCaseEntryAsync(caseId, text, actorCharacterId, actorName);

    public Task<NCPoliceCaseData?> SetCaseStatusAsync(
        long caseId,
        NCPoliceCaseStatus status,
        string reason,
        NCCharacterId actorCharacterId,
        string actorName)
        => database.SetNCPoliceCaseStatusAsync(caseId, status, reason, actorCharacterId, actorName);

    public Task<IReadOnlyList<NCPoliceWarrantData>> GetWarrantsAsync(int limit)
        => database.GetNCPoliceWarrantsAsync(limit);

    public Task<NCPoliceWarrantData?> CreateWarrantAsync(
        NCCharacterId target,
        long? caseId,
        NCPoliceWarrantType type,
        string reason,
        NCCharacterId actorCharacterId,
        string actorName)
        => database.CreateNCPoliceWarrantAsync(target, caseId, type, reason, actorCharacterId, actorName);

    public Task<NCPoliceWarrantData?> ResolveWarrantAsync(
        long warrantId,
        NCPoliceWarrantStatus status,
        string reason,
        NCCharacterId actorCharacterId,
        string actorName)
        => database.ResolveNCPoliceWarrantAsync(warrantId, status, reason, actorCharacterId, actorName);
}
