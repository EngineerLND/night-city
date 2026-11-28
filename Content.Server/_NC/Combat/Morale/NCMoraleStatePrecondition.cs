// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using Content.Server.NPC;
using Content.Server.NPC.HTN.Preconditions;

namespace Content.Server._NC.Combat.Morale;

/// <summary>
/// Met when the owner's morale is in one of the listed states, or, with <see cref="Invert"/>, in none of them.
/// NPCs without morale count as steady.
/// </summary>
public sealed partial class NCMoraleStatePrecondition : HTNPrecondition
{
    [Dependency] private IEntityManager _entities = default!;

    [DataField(required: true)]
    public List<NCMoraleState> States = new();

    [DataField]
    public bool Invert;

    public override bool IsMet(NPCBlackboard blackboard)
    {
        var owner = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);
        var state = _entities.TryGetComponent<NCMoraleComponent>(owner, out var morale)
            ? morale.State
            : NCMoraleState.Steady;
        return States.Contains(state) != Invert;
    }
}
