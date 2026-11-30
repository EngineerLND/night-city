// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Content.Shared._NC.Vehicle.AV.Systems;

namespace Content.Client._NC.Vehicle.AV.Systems;

/// <summary>Client side of the anti-AV EMP emitter: switching it on and off is predicted; the server fires.</summary>
public sealed partial class NCAVEmpEmitterSystem : SharedNCAVEmpEmitterSystem;
