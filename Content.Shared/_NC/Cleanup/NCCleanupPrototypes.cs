// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using Content.Shared._NC.Bank;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Shared._NC.Cleanup;

/// <summary>
/// What a city cleaning service pays for work: a flat price per item handed in at its depot and for every
/// <see cref="PuddleUnitVolume"/> of dirt mopped off the floor. Each payment is split between the worker's bonus and
/// the department budget.
/// </summary>
[Prototype("ncCleanupRates")]
public sealed partial class NCCleanupRatesPrototype : IPrototype
{
    public const string DefaultId = "NCCleanupDefault";

    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>The bank account that receives the budget share; its department's staff are the cleaners.</summary>
    [DataField(required: true)]
    public ProtoId<NCBankDepartmentPrototype> Department;

    /// <summary>Eddies paid for one item handed in, whatever it is.</summary>
    [DataField]
    public int PricePerItem = 5;

    /// <summary>Share of every payment that goes to the worker as a bonus; the rest goes to the department budget.</summary>
    [DataField]
    public float BonusShare = 0.3f;

    /// <summary>
    /// Volume of dirt (blood, oil, spilled chemicals; never water) that counts as one item when mopped up.
    /// Zero turns payment for mopping off.
    /// </summary>
    [DataField]
    public FixedPoint2 PuddleUnitVolume = FixedPoint2.New(10);
}
