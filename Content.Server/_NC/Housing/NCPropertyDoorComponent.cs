// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

namespace Content.Server._NC.Housing;

/// <summary>
/// Set at runtime on the outer doors of rentable properties. A locked door opens from outside only to a current key
/// card; an unlocked one opens to anybody. Rebuilt every round from the property markers, so nothing here is saved:
/// every door starts the round locked.
/// </summary>
[RegisterComponent]
public sealed partial class NCPropertyDoorComponent : Component
{
    [ViewVariables]
    public string PropertyId = string.Empty;

    [ViewVariables]
    public string DoorKey = string.Empty;

    /// <summary>Locked doors open from outside only to a key.</summary>
    [ViewVariables]
    public bool Locked = true;

    /// <summary>A rammed lock: the door stays open to anyone until the locks are changed.</summary>
    [ViewVariables]
    public bool Broken;

    /// <summary>Ram blows the lock has taken so far.</summary>
    [ViewVariables]
    public int Blows;
}
