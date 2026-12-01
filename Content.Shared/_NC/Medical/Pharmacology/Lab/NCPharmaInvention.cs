// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using System.Globalization;
using System.Linq;
using System.Text;

namespace Content.Shared._NC.Medical.Pharmacology.Lab;

/// <summary>What one ingredient contributes to an invented compound.</summary>
public readonly record struct NCIngredientTraits(
    string Reagent,
    string Category,
    float Potency,
    float Toxicity,
    string Side,
    string? Dependence,
    string? Organ = null,
    string? Visual = null);

/// <summary>The numbers of an invented compound, before they become a drug profile.</summary>
public readonly record struct NCInventedProfile(
    string Category,
    float Strength,
    float Primary,
    float Therapeutic,
    float Toxic,
    float Maximum,
    float Clearance,
    float Overdose,
    string? SideField,
    float SideValue,
    string? Dependence,
    string? Organ = null,
    string? Visual = null);

/// <summary>
/// Turns a set of ingredients into a compound. There is no randomness: the same ingredients always make the same
/// compound, in every world. What the ingredients lean towards decides what the compound does, how many of them
/// pull the same way decides how strong it is, and whatever pulls against it, or is simply harmful, makes it
/// dangerous. A neutraliser takes harm away.
/// </summary>
public static class NCPharmaInvention
{
    public const int MinimumIngredients = 2;
    public const int MaximumIngredients = 3;

    /// <summary>One number an action sets, from its weakest to its strongest form.</summary>
    private readonly record struct Effect(string Field, float Low, float High);

    /// <summary>
    /// What a kind of compound does: the fields it sets, the shift of pulse and pressure at full strength and the
    /// way its overdose goes (respiratory, cardiac, neurological, shock, hepatic, renal, psychosis).
    /// </summary>
    private sealed record Action(Effect[] Effects, float HeartRate, float BloodPressure, float[] Overdose);

    private static Effect E(string field, float low, float high) => new(field, low, high);

    private static readonly float[] OverdoseRespiratory = [1.8f, 1f, 1f, 1f, 0.8f, 0.6f, 0f];
    private static readonly float[] OverdoseCardiac = [0.5f, 2f, 0.8f, 0.6f, 0.6f, 0.8f, 0f];
    private static readonly float[] OverdoseShock = [0.6f, 1f, 0.6f, 1.8f, 0.6f, 0.8f, 0f];
    private static readonly float[] OverdoseOrgans = [0.6f, 0.6f, 0.6f, 0.6f, 1.4f, 1.3f, 0f];
    private static readonly float[] OverdoseMind = [0.6f, 0.6f, 1.5f, 0.5f, 1f, 0.8f, 0.8f];
    private static readonly float[] OverdoseHigh = [1f, 1f, 1.2f, 0.6f, 0.8f, 0.6f, 1.2f];

    private static readonly Dictionary<string, Action> Actions = new()
    {
        ["Analgesic"] = new([E("analgesiaAtTherapeutic", 0.3f, 0.8f)], -4f, -4f, OverdoseRespiratory),
        ["Anesthetic"] = new([
            E("anesthesiaAtTherapeutic", 0.4f, 0.9f),
            E("sedationAtTherapeutic", 0.3f, 0.8f),
            E("analgesiaAtTherapeutic", 0.3f, 0.8f),
        ], -15f, -18f, OverdoseRespiratory),
        ["Sedative"] = new([E("sedationAtTherapeutic", 0.3f, 0.7f)], -8f, -6f, OverdoseRespiratory),
        ["Stimulant"] = new([E("arousalAtTherapeutic", 0.3f, 0.7f)], 15f, 10f, OverdoseCardiac),
        ["Antibiotic"] = new([E("antibioticPowerAtTherapeutic", 0.5f, 0.95f)], 0f, 0f, OverdoseOrgans),
        ["Immunosuppressant"] = new([E("immunosuppressionAtTherapeutic", 0.3f, 0.8f)], 0f, 0f, OverdoseOrgans),
        ["Antitoxin"] = new([E("toxinRecoveryPerSecondAtTherapeutic", 0.5f, 1.5f)], 0f, 0f, OverdoseOrgans),
        ["Procoagulant"] = new([E("bleedingMultiplierAtTherapeutic", 0.8f, 0.45f)], 4f, 6f, OverdoseCardiac),
        ["Anticoagulant"] = new([E("bleedingMultiplierAtTherapeutic", 1.2f, 1.7f)], 0f, -4f, OverdoseShock),
        ["Vasopressor"] = new([E("cardiacOutputMultiplierAtTherapeutic", 1.08f, 1.25f)], 18f, 35f, OverdoseCardiac),
        ["Vasodilator"] = new([E("cardiacOutputMultiplierAtTherapeutic", 0.95f, 0.8f)], 10f, -25f, OverdoseShock),
        ["Antiarrhythmic"] = new([E("rhythmStabilityAtTherapeutic", 0.25f, 0.55f)], -8f, -5f, OverdoseCardiac),
        ["RespiratoryStimulant"] = new([
            E("respiratoryTransferMultiplierAtTherapeutic", 1.1f, 1.3f),
            E("oxygenationMultiplierAtTherapeutic", 1.03f, 1.1f),
        ], 10f, 5f, OverdoseMind),
        ["SyntheticOxygenCarrier"] = new([E("oxygenCarrierContributionAtTherapeutic", 0.1f, 0.35f)], 0f, 4f, OverdoseOrgans),
        ["NeuralStabilizer"] = new([
            E("crisisSuppressionPerSecondAtTherapeutic", 0.2f, 0.6f),
            E("sedationAtTherapeutic", 0.05f, 0.1f),
        ], -4f, 0f, OverdoseMind),
        ["NeuralRestorative"] = new([E("humanityRecoveryPerSecondAtTherapeutic", 0.008f, 0.033f)], 0f, 0f, OverdoseMind),
        ["CyberwareService"] = new([E("cyberwareRepairPerSecondAtTherapeutic", 0.001f, 0.004f)], 0f, 0f, OverdoseMind),
        ["CombatStimulant"] = new([
            E("movementSpeedMultiplierAtTherapeutic", 1.02f, 1.15f),
            E("meleeDamageMultiplierAtTherapeutic", 1.02f, 1.15f),
            E("staggerResistanceAtTherapeutic", 0.05f, 0.45f),
            E("arousalAtTherapeutic", 0.1f, 0.4f),
        ], 35f, 18f, OverdoseCardiac),
        ["Regenerative"] = new([
            E("woundHealingMultiplierAtTherapeutic", 1.2f, 1.8f),
            E("organRepairPerSecondAtTherapeutic", 0.0003f, 0.0015f),
        ], 4f, 0f, OverdoseOrgans),
        ["Toxicant"] = new([], 0f, 0f, OverdoseOrgans),
        ["Recreational"] = new([
            E("analgesiaAtTherapeutic", 0.1f, 0.3f),
            E("arousalAtTherapeutic", 0.1f, 0.3f),
        ], 8f, 4f, OverdoseHigh),
    };

    /// <summary>Organ damage per second of a poison, from the weakest to the strongest.</summary>
    private const float ToxinLow = 0.001f;
    private const float ToxinHigh = 0.004f;

    /// <summary>How hard a recreational compound colours sight, and how often it brings bliss.</summary>
    private const float VisualLow = 0.2f;
    private const float VisualHigh = 0.6f;
    private const float ElationLow = 0.5f;
    private const float ElationHigh = 2f;

    private static readonly Dictionary<string, (string Field, float Low, float High)> Sides = new()
    {
        ["rhythm"] = ("rhythmInstabilityAtTherapeutic", 0.03f, 0.12f),
        ["motor"] = ("motorControlMultiplierAtTherapeutic", 0.95f, 0.82f),
        ["respiratory"] = ("respiratoryTransferMultiplierAtTherapeutic", 0.95f, 0.85f),
        ["cardiac"] = ("cardiacOutputMultiplierAtTherapeutic", 1.08f, 1.25f),
    };

    public static bool IsCategory(string category) => Actions.ContainsKey(category);

    /// <summary>The key of a recipe: the ingredient reagents in a fixed order, so the order of choosing never matters.</summary>
    public static string KeyOf(IEnumerable<string> reagents) =>
        string.Join("+", reagents.OrderBy(reagent => reagent, StringComparer.Ordinal));

    public static string IdFor(string key) => "NCDrugInv" + NCLabSeed.Hash("invent:" + key).ToString("X8", CultureInfo.InvariantCulture);

    public static string CodeFor(string key) => "I" + NCLabSeed.Hash("invent:" + key).ToString("X8", CultureInfo.InvariantCulture)[4..];

    /// <summary>Combines the ingredients, or says no when they cannot make a compound that does anything.</summary>
    public static bool TryCombine(IReadOnlyList<NCIngredientTraits> ingredients, out NCInventedProfile profile)
    {
        profile = default;
        if (ingredients.Count is < MinimumIngredients or > MaximumIngredients)
            return false;

        var scores = new Dictionary<string, float>(StringComparer.Ordinal);
        foreach (var ingredient in ingredients)
        {
            if (ingredient.Category.Length == 0 || !Actions.ContainsKey(ingredient.Category))
                continue;
            scores[ingredient.Category] = scores.GetValueOrDefault(ingredient.Category) + ingredient.Potency;
        }

        if (scores.Count == 0)
            return false;

        var category = scores.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal).First();
        var action = Actions[category.Key];
        var pulling = category.Value;
        var against = scores.Where(pair => pair.Key != category.Key).Sum(pair => pair.Value);
        var strength = Math.Clamp(pulling / 1.4f, 0.1f, 1f);

        var harm = 0f;
        foreach (var ingredient in ingredients)
            harm += ingredient.Toxicity;
        harm = harm / ingredients.Count + against * 0.3f;
        harm = Math.Clamp(harm, 0.05f, 1f);

        var therapeutic = Round(Lerp(7f, 3f, strength), 1);
        var toxic = Round(therapeutic * Lerp(4.5f, 1.4f, harm), 1);
        var maximum = Round(toxic * 3f, 1);
        var clearance = Round(0.06f - 0.015f * (ingredients.Count - 1), 3);
        var overdose = Round(0.6f + harm * 0.8f, 1);

        string? sideField = null;
        var sideValue = 0f;
        foreach (var ingredient in ingredients.OrderBy(ingredient => ingredient.Reagent, StringComparer.Ordinal))
        {
            if (ingredient.Side.Length == 0 || !Sides.TryGetValue(ingredient.Side, out var side))
                continue;
            sideField = side.Field;
            sideValue = Round(Lerp(side.Low, side.High, harm), 2);
            break;
        }

        var ordered = ingredients.OrderBy(ingredient => ingredient.Reagent, StringComparer.Ordinal).ToList();
        var dependence = ordered
            .Select(ingredient => ingredient.Dependence)
            .FirstOrDefault(found => !string.IsNullOrEmpty(found));

        // A poison strikes the organ its ingredients aim at; a high colours sight the way its ingredients do.
        string? organ = null;
        if (category.Key == "Toxicant")
        {
            organ = ordered.Select(ingredient => ingredient.Organ).FirstOrDefault(found => !string.IsNullOrEmpty(found)) ??
                    "Metabolism";
        }

        string? visual = null;
        if (category.Key == "Recreational")
        {
            visual = ordered.Select(ingredient => ingredient.Visual).FirstOrDefault(found => !string.IsNullOrEmpty(found)) ??
                     "Wobble";
        }

        profile = new NCInventedProfile(
            category.Key,
            strength,
            strength,
            therapeutic,
            toxic,
            maximum,
            clearance,
            overdose,
            sideField,
            sideValue,
            dependence,
            organ,
            visual);
        return true;
    }

    /// <summary>The prototype text of the compound, in the shape every drug profile has.</summary>
    public static string ToYaml(string key, NCInventedProfile profile)
    {
        var builder = new StringBuilder();
        builder.AppendLine("- type: ncDrugProfile");
        builder.AppendLine($"  id: {IdFor(key)}");
        builder.AppendLine($"  category: {profile.Category}");
        builder.AppendLine($"  feedstock: {NCCompoundGenerator.FeedstockFor(profile.Category)}");
        builder.AppendLine("  codename: nc-lab-codename-invented");
        builder.AppendLine($"  codenameCode: {CodeFor(key)}");
        builder.AppendLine("  interactionsCharted: false");
        if (profile.Dependence != null)
            builder.AppendLine($"  dependence: {profile.Dependence}");

        builder.AppendLine($"  maximumConcentration: {Format(profile.Maximum)}");
        builder.AppendLine("  removalConcentration: 0.05");
        builder.AppendLine("  minimumEffectiveConcentration: 1");
        builder.AppendLine($"  therapeuticConcentration: {Format(profile.Therapeutic)}");
        builder.AppendLine($"  toxicConcentration: {Format(profile.Toxic)}");
        builder.AppendLine($"  clearancePerSecond: {Format(profile.Clearance)}");
        builder.AppendLine("  baselineClearanceFraction: 0.1");
        builder.AppendLine("  liverClearanceFraction: 0.5");
        builder.AppendLine("  kidneyClearanceFraction: 0.3");
        var action = Actions[profile.Category];
        foreach (var effect in action.Effects)
        {
            // The side effect wins over a field the action shares with it, so no field is written twice.
            if (effect.Field == profile.SideField)
                continue;
            builder.AppendLine($"  {effect.Field}: {Format(Round(Lerp(effect.Low, effect.High, profile.Strength), 4))}");
        }

        if (profile.SideField != null)
            builder.AppendLine($"  {profile.SideField}: {Format(profile.SideValue)}");

        var reach = Lerp(0.5f, 1f, profile.Strength);
        if (action.HeartRate != 0f)
            builder.AppendLine($"  heartRateDeltaAtTherapeutic: {Format(Round(action.HeartRate * reach, 0))}");
        if (action.BloodPressure != 0f)
            builder.AppendLine($"  bloodPressureDeltaAtTherapeutic: {Format(Round(action.BloodPressure * reach, 0))}");

        if (profile.Organ != null)
        {
            builder.AppendLine("  organToxicityPerSecondAtTherapeutic:");
            builder.AppendLine($"    {profile.Organ}: {Format(Round(Lerp(ToxinLow, ToxinHigh, profile.Strength), 4))}");
        }

        if (profile.Visual != null)
        {
            builder.AppendLine("  visualsAtTherapeutic:");
            builder.AppendLine($"    {profile.Visual}: {Format(Round(Lerp(VisualLow, VisualHigh, profile.Strength), 2))}");
            builder.AppendLine("  hallucinationsPerMinuteAtTherapeutic:");
            builder.AppendLine($"    Elation: {Format(Round(Lerp(ElationLow, ElationHigh, profile.Strength), 1))}");
        }

        var weights = action.Overdose;
        builder.AppendLine("  overdose:");
        builder.AppendLine($"    respiratory: {Format(weights[0])}");
        builder.AppendLine($"    cardiac: {Format(weights[1])}");
        builder.AppendLine($"    neurological: {Format(weights[2])}");
        builder.AppendLine($"    shock: {Format(weights[3])}");
        builder.AppendLine($"    hepatic: {Format(weights[4])}");
        builder.AppendLine($"    renal: {Format(weights[5])}");
        if (weights[6] > 0f)
            builder.AppendLine($"    psychosis: {Format(weights[6])}");
        builder.AppendLine($"  overdoseBurdenPerSecondAtMaximum: {Format(profile.Overdose)}");
        return builder.ToString();
    }

    private static float Lerp(float from, float to, float amount) => from + (to - from) * amount;

    private static float Round(float value, int digits) => MathF.Round(value, digits);

    private static string Format(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
