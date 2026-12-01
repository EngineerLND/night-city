// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

namespace Content.Server._NC.Persistence.RoundSnapshot;

/// <summary>
/// Transient marker that ties a root of the saved city delta to its placement record. It exists only while the
/// delta is being written or restored and never stays on a live entity.
/// </summary>
[RegisterComponent]
public sealed partial class NCCityMapDeltaRootComponent : Component
{
    [DataField]
    public int Index;
}
