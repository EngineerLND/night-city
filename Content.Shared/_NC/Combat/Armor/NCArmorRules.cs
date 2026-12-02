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
    /// Resolves already filtered sections as consecutive layers: the hit loses damage on each layer in turn, so
    /// the SPs of up to <see cref="MaxCountedLayers"/> strongest layers add up. The bullet passes the layers from
    /// the outside in: every layer it goes through is ablated, and so is the layer that stops it.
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

        // Walk the layers from the outside in. A layer the bullet goes through is ablated, and so is the layer where
        // the protection gathered so far is enough to stop it: a stopped hit still wears the armor that caught it.
        // Nothing beneath that layer is touched.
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
        var worn = new HashSet<NCArmorSectionHandle>(pierced);
        if (stoppingSection is { } stopper)
            worn.Add(stopper);
        var ablationApplied = ablation > 0 && worn.Count > 0 ? ablation : 0;

        var resolvedSections = new NCArmorSectionResolution[participating.Count];
        for (var i = 0; i < participating.Count; i++)
        {
            var section = participating[i];
            var currentAfter = ablationApplied > 0 && worn.Contains(section.Handle)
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
    /// Layers stop a hit one after another, so their SPs simply add up.
    /// </summary>
    public static FixedPoint2 Combine(IEnumerable<FixedPoint2> layers)
    {
        var total = FixedPoint2.Zero;
        foreach (var sp in layers)
        {
            if (sp > FixedPoint2.Zero)
                total += sp;
        }

        return total;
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
