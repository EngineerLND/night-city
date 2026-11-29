// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._NC.Factions;

/// <summary>
/// A character's standings with every faction, mirrored onto their body for the character window. The server keeps
/// the authoritative values per character profile.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(raiseAfterAutoHandleState: true)]
public sealed partial class NCFactionStandingComponent : Component
{
    [AutoNetworkedField]
    public Dictionary<ProtoId<NCFactionPrototype>, int> Standings = new();

    public override bool SendOnlyToOwner => true;
}
