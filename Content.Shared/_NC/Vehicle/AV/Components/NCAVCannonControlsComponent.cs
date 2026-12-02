// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using Robust.Shared.GameStates;

namespace Content.Shared._NC.Vehicle.AV.Components;

/// <summary>
/// The gunner's grip on an AV's cannon: held while sitting at the gunner console. Shooting with it fires the cannon in
/// the AV's nose, not the hand; using it switches between this level and the level below.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class NCAVCannonControlsComponent : Component
{
    /// <summary>The gunner console these controls belong to.</summary>
    [AutoNetworkedField]
    public EntityUid? Console;

    /// <summary>
    /// The level the gunner aims at and looks at, relative to the AV: 0 across its own level, -1 down to the level
    /// below, +1 up to the level above.
    /// </summary>
    [AutoNetworkedField]
    public int Level;
}

/// <summary>
/// On whoever holds the cannon controls: they see the AV from outside, from above, with the cabin walls no longer in
/// the way, zoomed out, and looking at the level the controls aim at.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class NCAVGunnerViewComponent : Component
{
    /// <summary>The AV grid the gunner sits in; its hull is drawn closed for them.</summary>
    [AutoNetworkedField]
    public EntityUid? Grid;

    /// <summary>The controls in the gunner's hand, which carry the aimed level.</summary>
    [AutoNetworkedField]
    public EntityUid? Controls;

    /// <summary>Server only: whether the gunner's eye drew its field of view before they took the controls.</summary>
    [ViewVariables]
    public bool HadFov = true;
}
