// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using Robust.Shared.Prototypes;

namespace Content.Shared._NC.Cleanup;

/// <summary>
/// A cleaning service depot terminal. It counts what lies on the depot pallets next to it and, on a button press,
/// pays for all of it and takes it away.
/// </summary>
[RegisterComponent]
public sealed partial class NCCleanupDepotComponent : Component
{
    [DataField]
    public ProtoId<NCCleanupRatesPrototype> Rates = NCCleanupRatesPrototype.DefaultId;

    /// <summary>Depot pallets within this many tiles of the terminal are used.</summary>
    [DataField]
    public float PalletRange = 2.5f;
}

/// <summary>Anything lying on this pallet, loose or in a crate or bag, is taken by the nearest depot terminal.</summary>
[RegisterComponent]
public sealed partial class NCCleanupPalletComponent : Component;
