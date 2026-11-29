// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Content.Shared._NC.Combat.Targeting;
using Content.Shared._NC.Medical.Wounds;
using Content.Shared.Body;
using Robust.Shared.Prototypes;

namespace Content.Server._NC.Medical.Wounds;

/// <summary>
/// A body only tracks so many wounds. Trauma beyond that limit folds into the closest wound it already has, so its
/// bleeding stays attached to something that pressure, dressings and surgery can treat.
/// </summary>
public static class NCWoundOverflow
{
    /// <summary>
    /// The wound that new trauma or loose bleeding should join: the same zone, then the same body part, an open
    /// wound over a closed one, then the same kind of wound, then the worst wound. Healed wounds are leaving the
    /// body and never take anything.
    /// </summary>
    public static NCWoundRecord? PickTarget(
        IEnumerable<NCWoundRecord> wounds,
        ProtoId<NCTargetZonePrototype>? zone,
        ProtoId<OrganCategoryPrototype>? region,
        NCWoundType? type)
    {
        NCWoundRecord? best = null;
        var bestScore = int.MinValue;
        foreach (var wound in wounds)
        {
            if (wound.ClosureState == NCWoundClosureState.Healed)
                continue;

            var score = 0;
            if (zone != null && wound.TargetZone == zone.Value)
                score += 8;
            if (region != null && wound.RegionCategory == region.Value)
                score += 4;
            if (wound.ClosureState == NCWoundClosureState.Open)
                score += 2;
            if (type != null && wound.WoundType == type.Value)
                score += 1;

            if (score > bestScore ||
                score == bestScore && best != null && wound.IntegrityDamage > best.IntegrityDamage)
            {
                best = wound;
                bestScore = score;
            }
        }

        return best;
    }

    /// <summary>
    /// Adds bleeding to a wound. A closed wound that takes fresh bleeding is open again: the new trauma tore it.
    /// </summary>
    public static void AddBleeding(NCWoundRecord wound, float external, float internalRate, TimeSpan now)
    {
        external = MathF.Max(0f, external);
        internalRate = MathF.Max(0f, internalRate);
        if (external <= 0f && internalRate <= 0f)
            return;

        wound.ExternalBleedRate += external;
        wound.InitialExternalBleedRate += external;
        wound.InternalBleedRate += internalRate;
        wound.InitialInternalBleedRate += internalRate;
        Reopen(wound);
        wound.PrimaryBleedKind = ResolvePrimaryBleed(wound);
        wound.ModifiedAt = now;
    }

    public static void Reopen(NCWoundRecord wound)
    {
        if (wound.ClosureState == NCWoundClosureState.Open)
            return;

        wound.ClosureState = NCWoundClosureState.Open;
        wound.Stage = NCWoundStage.Reopened;
    }

    public static NCBleedKind ResolvePrimaryBleed(NCWoundRecord wound)
    {
        if (wound.PrimaryBleedKind == NCBleedKind.Arterial)
            return NCBleedKind.Arterial;
        if (wound.ExternalBleedRate > 0f)
            return wound.Severity == NCWoundSeverity.Minor ? NCBleedKind.Capillary : NCBleedKind.Venous;
        return wound.InternalBleedRate > 0f ? NCBleedKind.Internal : NCBleedKind.None;
    }
}
