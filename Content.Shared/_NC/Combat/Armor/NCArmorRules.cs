// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using System.Linq;
using Content.Shared.FixedPoint;

namespace Content.Shared._NC.Combat.Armor;

/// <summary>
/// Side-effect-free armor arithmetic shared by server resolution and deterministic tests.
/// </summary>
public static class NCArmorRules
{
    /// <summary>Most armor layers that add protection to one hit; any further layers are ignored.</summary>
    public const int MaxCountedLayers = 3;

    public const int ImplantDepth = 0;
    public const int UnderClothingDepth = 1;
    public const int WornArmorDepth = 2;
    public const int OuterGearDepth = 3;

    /// <summary>
    /// Resolves already filtered sections with the Cyberpunk 2020 layering table: the strongest layer counts in
    /// full and each weaker one adds a bonus that shrinks as the gap grows (never more than its own SP), up to
    /// <see cref="MaxCountedLayers"/> layers. The bullet then passes the layers from the outside in: every layer
    /// it goes through is ablated, and the layer where the combined protection so far stops it is not.
    /// </summary>
    public static NCArmorResolution Resolve(
        in NCArmorResolveRequest request,
        IReadOnlyList<NCArmorSectionSnapshot> collectedSections)
    {
        var rawDamage = FixedPoint2.Max(FixedPoint2.Zero, request.RawDamage);
        var unique = new HashSet<NCArmorSectionHandle>();
        var participating = new List<NCArmorSectionSnapshot>(collectedSections.Count);

        foreach (var section in collectedSections)
        {
            if (!unique.Add(section.Handle))
                continue;

            var maxSp = FixedPoint2.Max(FixedPoint2.Zero, section.MaxSp);
            var currentSp = FixedPoint2.Clamp(section.CurrentSp, FixedPoint2.Zero, maxSp);
            if (currentSp <= FixedPoint2.Zero)
                continue;

            participating.Add(section with
            {
                MaxSp = maxSp,
                CurrentSp = currentSp,
            });
        }

        // The strongest layers count; ties go to the outer one, which the bullet meets first.
        var counted = participating
            .OrderByDescending(section => section.CurrentSp)
            .ThenByDescending(section => section.Depth)
            .Take(MaxCountedLayers)
            .Select(section => section.Handle)
            .ToHashSet();
        var effectiveSp = Combine(participating
            .Where(section => counted.Contains(section.Handle))
            .Select(section => section.CurrentSp));

        var hasArmor = participating.Count > 0;
        var stopped = hasArmor && rawDamage <= effectiveSp;
        var penetrated = hasArmor && rawDamage > effectiveSp;
        var postArmorDamage = stopped
            ? FixedPoint2.Zero
            : FixedPoint2.Max(FixedPoint2.Zero, rawDamage - effectiveSp);
        var ablation = Math.Max(0, request.AblationAmount);

        // Walk the layers from the outside in. A layer the bullet goes through is ablated; the layer where the
        // protection gathered so far is enough stops it, and nothing beneath is touched.
        var pierced = new HashSet<NCArmorSectionHandle>();
        var passed = new List<FixedPoint2>();
        NCArmorSectionHandle? stoppingSection = null;
        foreach (var section in participating
                     .OrderByDescending(section => section.Depth)
                     .ThenByDescending(section => section.CurrentSp))
        {
            if (counted.Contains(section.Handle))
                passed.Add(section.CurrentSp);

            if (rawDamage <= Combine(passed))
            {
                stoppingSection = section.Handle;
                break;
            }

            pierced.Add(section.Handle);
        }

        var strongest = participating
            .Where(section => counted.Contains(section.Handle))
            .OrderByDescending(section => section.CurrentSp)
            .Select(section => (NCArmorSectionHandle?) section.Handle)
            .FirstOrDefault();
        var effectiveSection = stopped ? stoppingSection ?? strongest : strongest;
        var ablationApplied = ablation > 0 && pierced.Count > 0 ? ablation : 0;

        var resolvedSections = new NCArmorSectionResolution[participating.Count];
        for (var i = 0; i < participating.Count; i++)
        {
            var section = participating[i];
            var currentAfter = ablationApplied > 0 && pierced.Contains(section.Handle)
                ? FixedPoint2.Max(FixedPoint2.Zero, section.CurrentSp - ablationApplied)
                : section.CurrentSp;

            resolvedSections[i] = new NCArmorSectionResolution(
                section.Handle,
                section.MaxSp,
                section.CurrentSp,
                currentAfter,
                section.Rigid,
                section.Sealed,
                counted.Contains(section.Handle));
        }

        return new NCArmorResolution(
            request.Target,
            request.ActualZone,
            request.DamageClass,
            rawDamage,
            effectiveSp,
            postArmorDamage,
            stopped,
            penetrated,
            ablationApplied,
            effectiveSection,
            resolvedSections);
    }

    /// <summary>
    /// Combines layer SPs with the Cyberpunk 2020 table: the strongest counts in full, and each next one, from
    /// strongest to weakest, adds 5, 4, 3, 2 or 1 as the gap to the protection so far grows (0-4, 5-8, 9-14,
    /// 15-20, 21-26; nothing from 27), but never more than its own SP.
    /// </summary>
    public static FixedPoint2 Combine(IEnumerable<FixedPoint2> layers)
    {
        FixedPoint2? total = null;
        foreach (var sp in layers.OrderByDescending(sp => sp))
        {
            if (sp <= FixedPoint2.Zero)
                continue;

            if (total is not { } current)
            {
                total = sp;
                continue;
            }

            var gap = (float) (current - sp);
            var bonus = gap switch
            {
                < 5f => 5,
                < 9f => 4,
                < 15f => 3,
                < 21f => 2,
                < 27f => 1,
                _ => 0,
            };
            total = current + FixedPoint2.Min(FixedPoint2.New(bonus), sp);
        }

        return total ?? FixedPoint2.Zero;
    }

    /// <summary>
    /// Resolves a condition stage from YAML thresholds without relying on enum ordering.
    /// </summary>
    public static NCArmorConditionStage GetConditionStage(
        FixedPoint2 currentSp,
        FixedPoint2 maxSp,
        IReadOnlyList<NCArmorConditionStageDefinition> stages)
    {
        if (maxSp <= FixedPoint2.Zero || currentSp <= FixedPoint2.Zero)
            return NCArmorConditionStage.Destroyed;

        var fraction = (float) (FixedPoint2.Clamp(currentSp, FixedPoint2.Zero, maxSp) / maxSp);
        var selected = NCArmorConditionStage.Destroyed;
        var selectedThreshold = float.NegativeInfinity;

        foreach (var definition in stages)
        {
            if (!float.IsFinite(definition.MinimumFraction) ||
                definition.MinimumFraction < 0f ||
                definition.MinimumFraction > 1f ||
                fraction < definition.MinimumFraction ||
                definition.MinimumFraction <= selectedThreshold)
            {
                continue;
            }

            selected = definition.Stage;
            selectedThreshold = definition.MinimumFraction;
        }

        return selected;
    }
}
