// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using Robust.Shared.Serialization;

namespace Content.Shared._NC.Cleanup;

[Serializable, NetSerializable]
public enum NCCleanupUiKey : byte
{
    Key,
}

/// <summary>What the pallets hold and what handing it in pays.</summary>
[Serializable, NetSerializable]
public sealed class NCCleanupUiState(
    bool palletFound,
    bool employee,
    int items,
    int pricePerItem,
    long total,
    long bonus,
    long budget) : BoundUserInterfaceState
{
    public readonly bool PalletFound = palletFound;
    public readonly bool Employee = employee;
    public readonly int Items = items;
    public readonly int PricePerItem = pricePerItem;
    public readonly long Total = total;
    public readonly long Bonus = bonus;
    public readonly long Budget = budget;
}

/// <summary>Hands in everything on the pallets.</summary>
[Serializable, NetSerializable]
public sealed class NCCleanupSendMessage : BoundUserInterfaceMessage;
