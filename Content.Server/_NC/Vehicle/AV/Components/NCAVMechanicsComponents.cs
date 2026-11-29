// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using Content.Shared.Chemistry.Reagent;
using Robust.Shared.Prototypes;

namespace Content.Server._NC.Vehicle.AV.Components;

/// <summary>The AV's fuel tank: the lift fans burn its reagent while airborne; an empty tank leaves no lift.</summary>
[RegisterComponent]
public sealed partial class NCAVFuelTankComponent : Component
{
    [DataField]
    public string Solution = "tank";

    [DataField]
    public ProtoId<ReagentPrototype> Reagent = "NCCHOOH2";
}

/// <summary>The AV's flight computer (its pilot console): damage weakens control and, past half, stabilisation.</summary>
[RegisterComponent]
public sealed partial class NCAVAvionicsComponent : Component
{
    /// <summary>Structural damage at which the avionics are dead.</summary>
    [DataField]
    public float BreakDamage = 90f;
}
