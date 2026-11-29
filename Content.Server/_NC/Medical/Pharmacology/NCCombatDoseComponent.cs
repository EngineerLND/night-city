// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Content.Shared._NC.Medical.Pharmacology;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server._NC.Medical.Pharmacology;

/// <summary>
/// An NPC that carries a fight drug and jams it in once a fight gets real: each confirmed hit on it may set it off.
/// A dose that was never used is found on the body.
/// </summary>
[RegisterComponent]
public sealed partial class NCCombatDoseComponent : Component
{
    [DataField(required: true)]
    public ProtoId<NCDrugProfilePrototype> Drug;

    /// <summary>Concentration one dose gives, the same as a player's injector of the drug.</summary>
    [DataField]
    public float Concentration = 5f;

    /// <summary>Doses carried.</summary>
    [DataField]
    public int Charges = 1;

    /// <summary>Chance that a confirmed hit makes it reach for a dose.</summary>
    [DataField]
    public float Chance = 0.4f;

    /// <summary>The injector a carried but unused dose leaves on the body.</summary>
    [DataField]
    public EntProtoId? DroppedItem;

    /// <summary>Chance each unused dose survives the fight and can be found on the body.</summary>
    [DataField]
    public float DropChance = 0.35f;

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/Items/hypospray.ogg");
}
