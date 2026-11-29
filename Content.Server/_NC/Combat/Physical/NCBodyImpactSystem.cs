// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using System.Numerics;
using Content.Shared._NC.ActionResolution;
using Content.Shared._NC.Combat.Physical;
using Content.Shared._NC.Combat.Targeting;
using Content.Shared._NC.Medical.Anatomy;
using Content.Shared._NC.Medical.Cyberware;
using Content.Shared._NC.Medical.Cyberware.Visuals;
using Content.Shared._NC.Medical.Trauma;
using Content.Shared.Body;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._NC.Combat.Physical;

/// <summary>
/// Applies whole-body blunt impacts (falls, crashes, being run over) through <see cref="NCBodyImpactPatternPrototype"/>:
/// the trauma is split into wounds by zone and goes straight to medicine, without worn armor in the way.
/// </summary>
public sealed partial class NCBodyImpactSystem : EntitySystem
{
    private static readonly ProtoId<OrganCategoryPrototype> LegLeft = "LegLeft";
    private static readonly ProtoId<OrganCategoryPrototype> LegRight = "LegRight";

    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IGameTiming _timing = default!;

    /// <summary>
    /// Spreads <paramref name="trauma"/> over the body by the pattern. Returns true when medicine took at least
    /// one wound, which means the caller must not fall back to compatibility damage.
    /// </summary>
    public bool TryApply(
        EntityUid target,
        ProtoId<NCBodyImpactPatternPrototype> patternId,
        float trauma,
        Vector2 direction,
        EntityUid? instigator = null,
        NCActionResolutionId? resolution = null)
    {
        if (!HasComp<NCMedicalBodyComponent>(target) || !float.IsFinite(trauma) || trauma <= 0f ||
            !_prototypes.TryIndex(patternId, out var pattern))
        {
            return false;
        }

        trauma *= Cushion(target, pattern);
        NCBodyImpactStage? stage = null;
        foreach (var candidate in pattern.Stages)
        {
            if (trauma >= candidate.Minimum && (stage == null || candidate.Minimum >= stage.Minimum))
                stage = candidate;
        }

        if (stage == null)
            return false;

        var id = resolution is { IsValid: true } trusted ? trusted : NCActionResolutionId.New();
        uint sequence = 0;
        var handled = false;
        foreach (var hit in stage.Hits)
        {
            if (hit.Chance < 1f && !_random.Prob(Math.Clamp(hit.Chance, 0f, 1f)))
                continue;

            var amount = trauma * hit.Share;
            if (amount < pattern.MinimumWound || !_prototypes.TryIndex(hit.Zone, out var zone))
                continue;

            var value = FixedPoint2.New(amount);
            var request = new NCCombatTraumaRequest(id, 0, ++sequence, target, instigator, null, null,
                hit.Zone, zone.MedicalRegionCategory, pattern.TraumaProfile, new DamageSpecifier(), value,
                FixedPoint2.Zero, value, FixedPoint2.Zero, Vector2.Zero, direction, NCTraumaFlags.None, 0f,
                _timing.CurTime);
            var ev = new NCCombatTraumaRequestedEvent(request);
            RaiseLocalEvent(target, ref ev);
            handled |= ev.Handled;
        }

        return handled;
    }

    /// <summary>A reinforced skeleton and cyberlegs take part of the impact off flesh and bone.</summary>
    private float Cushion(EntityUid target, NCBodyImpactPatternPrototype pattern)
    {
        var factor = 1f;
        if (pattern.ReinforcedFactor < 1f && CompOrNull<NCSkeletalSupportBodyComponent>(target)?.Reinforced == true)
            factor *= pattern.ReinforcedFactor;

        if (pattern.CyberLegFactor < 1f)
        {
            var query = EntityQueryEnumerator<NCCyberwareExteriorComponent, OrganComponent>();
            while (query.MoveNext(out _, out _, out var organ))
            {
                if (organ.Body == target && (organ.Category == LegLeft || organ.Category == LegRight))
                    factor *= pattern.CyberLegFactor;
            }
        }

        return factor;
    }
}
