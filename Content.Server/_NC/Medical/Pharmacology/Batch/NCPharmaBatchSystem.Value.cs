// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Content.Shared._NC.Medical.Pharmacology;
using Content.Shared._NC.Medical.Pharmacology.Batch;

namespace Content.Server._NC.Medical.Pharmacology.Batch;

/// <summary>
/// What a pack of doses is worth on the street. The harder its compounds are to make, the more each dose fetches;
/// the real quality of the batch (not its label) and its laboratory record raise or cut that.
/// </summary>
public sealed partial class NCPharmaBatchSystem
{
    /// <summary>
    /// Street value of the doses left in a pack, before a buyer's share. An empty pack, or one whose batch is unknown,
    /// is worth nothing as a medicine.
    /// </summary>
    public bool TryGetStreetValue(EntityUid pack, out int value)
    {
        value = 0;
        if (!TryComp<NCPharmaContainerComponent>(pack, out var container))
            return false;

        if (container.Doses <= 0 ||
            !TryGetBatch(container.BatchId, out var batch) ||
            !TryGetFormula(batch.Formula, out var formula) ||
            !TryGetCoreProfiles(formula, out var cores))
        {
            return true;
        }

        var perDose = DoseValue(cores, formula.TargetConcentration, batch.Actual, container.PurityLoss, batch.QcState);
        value = Math.Max(0, (int) MathF.Floor(perDose * container.Doses));
        return true;
    }

    /// <summary>Street value of one dose: tier price, strength of the dose and real quality.</summary>
    public static float DoseValue(
        IReadOnlyList<NCDrugProfilePrototype> cores,
        float targetConcentration,
        NCPharmaQuality actual,
        float purityLoss,
        NCPharmaQcState qcState)
    {
        if (cores.Count == 0)
            return 0f;

        var tier = NCPharmaComplexity.MinimumTier;
        foreach (var core in cores)
            tier = Math.Max(tier, NCPharmaComplexity.ResolveTier(core));

        // A second compound in the formula is a combination product and is worth a little more.
        var basePrice = NCPharmaComplexity.BaseDosePrice(tier) * (1f + 0.15f * (cores.Count - 1));

        // A weak dose of a strong compound is worth less; an overpowered one barely more.
        var strength = targetConcentration > 0f
            ? Math.Clamp(actual.Concentration / targetConcentration, 0.2f, 1.25f)
            : 1f;

        var purity = Math.Clamp(actual.Purity - purityLoss, 0f, 1f);
        var quality = purity * purity *
                      (0.6f + 0.4f * Math.Clamp(actual.Sterility, 0f, 1f)) *
                      (0.8f + 0.2f * Math.Clamp(actual.Homogeneity, 0f, 1f));

        var record = qcState switch
        {
            NCPharmaQcState.Certified => 1.25f,
            NCPharmaQcState.PartialQc => 1f,
            NCPharmaQcState.Rejected => 0.35f,
            NCPharmaQcState.Recalled => 0.2f,
            _ => 0.85f,
        };

        return basePrice * strength * quality * record;
    }
}
