// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using Content.Shared.FixedPoint;

namespace Content.Shared._NC.Cleanup;

/// <summary>
/// Raised when a mop takes dirt off a puddle. <see cref="Volume"/> is what was removed apart from the water the mop
/// puts down in its place, so a puddle of clean water adds nothing.
/// </summary>
[ByRefEvent]
public readonly record struct NCPuddleMoppedEvent(EntityUid User, EntityUid Puddle, FixedPoint2 Volume);
