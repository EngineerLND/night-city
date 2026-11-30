// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

namespace Content.Server._NC.Forensics;

/// <summary>
/// Raised on whatever a forensic scanner scans, after the vanilla traces are read. NC systems add what they can
/// tell about it: a casing's ballistics, a gun's serial, a body's wounds, a hidden tracker. Each line is shown in
/// the scanner under its own heading and printed with the report.
/// </summary>
public sealed class NCForensicFindingsEvent(EntityUid scanner, EntityUid user) : EntityEventArgs
{
    public readonly EntityUid Scanner = scanner;
    public readonly EntityUid User = user;
    public readonly List<string> Lines = new();
}
