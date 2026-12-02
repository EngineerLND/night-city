// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

namespace Content.Client._NC.ZLevels.Core;

/// <summary>
/// Raised on the local player before the viewport draws the Z-levels. A non-zero <see cref="Shift"/> draws the level
/// that many levels above (positive) or below (negative) the player's own as if the player stood there: straight down
/// onto it, without the usual depth offset, with the levels under it showing through its openings as usual.
/// </summary>
[ByRefEvent]
public record struct NCGetZLevelViewShiftEvent(int Shift);
