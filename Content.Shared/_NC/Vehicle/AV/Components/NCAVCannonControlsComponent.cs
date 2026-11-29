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

    /// <summary>Shells go down to the level below instead of across this one.</summary>
    [AutoNetworkedField]
    public bool LevelBelow;
}
