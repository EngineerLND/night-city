// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Content.Shared._NC.Combat.Targeting;
using Content.Shared._NC.Medical.Trauma;
using Robust.Shared.Prototypes;

namespace Content.Shared._NC.Combat.Physical;

/// <summary>
/// How a whole-body blunt impact (a fall, a crash, being run over) spreads over the body. The trauma is split into
/// several wounds by zone instead of landing as one bullet-like hit, and it does not pass through worn armor: a
/// vest is not a crash pad. The worse the impact, the more of the body it reaches.
/// </summary>
[Prototype("ncBodyImpactPattern")]
public sealed partial class NCBodyImpactPatternPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField]
    public ProtoId<NCTraumaProfilePrototype> TraumaProfile { get; private set; } = "BluntImpact";

    /// <summary>The stage with the highest minimum the trauma reaches is used.</summary>
    [DataField(required: true)]
    public List<NCBodyImpactStage> Stages { get; private set; } = new();

    /// <summary>Wounds smaller than this are not worth a wound and are dropped.</summary>
    [DataField]
    public float MinimumWound { get; private set; } = 0.5f;

    /// <summary>Trauma multiplier for a body with a muscle-bone lace or a linear frame: it takes the landing.</summary>
    [DataField]
    public float ReinforcedFactor { get; private set; } = 1f;

    /// <summary>Trauma multiplier for each cyberleg, which absorbs the shock instead of flesh and bone.</summary>
    [DataField]
    public float CyberLegFactor { get; private set; } = 1f;

    /// <summary>The stage this much trauma reaches, or null when it reaches none.</summary>
    public NCBodyImpactStage? StageFor(float trauma) => StageFor(Stages, trauma);

    public static NCBodyImpactStage? StageFor(IEnumerable<NCBodyImpactStage> stages, float trauma)
    {
        NCBodyImpactStage? stage = null;
        foreach (var candidate in stages)
        {
            if (trauma >= candidate.Minimum && (stage == null || candidate.Minimum >= stage.Minimum))
                stage = candidate;
        }

        return stage;
    }
}

[DataDefinition]
public sealed partial class NCBodyImpactStage
{
    /// <summary>Total trauma from which this stage applies.</summary>
    [DataField]
    public float Minimum { get; set; }

    [DataField(required: true)]
    public List<NCBodyImpactHit> Hits { get; private set; } = new();
}

[DataDefinition]
public sealed partial class NCBodyImpactHit
{
    [DataField(required: true)]
    public ProtoId<NCTargetZonePrototype> Zone { get; private set; }

    /// <summary>Share of the total trauma this wound takes.</summary>
    [DataField]
    public float Share { get; private set; } = 1f;

    /// <summary>Chance the wound happens at all, for the zones a body only sometimes lands on.</summary>
    [DataField]
    public float Chance { get; private set; } = 1f;
}
