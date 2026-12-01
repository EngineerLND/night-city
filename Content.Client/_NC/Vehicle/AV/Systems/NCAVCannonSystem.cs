// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using Content.Shared._NC.Vehicle.AV.Systems;

namespace Content.Client._NC.Vehicle.AV.Systems;

/// <summary>Client side of the AV cannon: predicted shots are cancelled; the server fires.</summary>
public sealed partial class NCAVCannonSystem : SharedNCAVCannonSystem;
