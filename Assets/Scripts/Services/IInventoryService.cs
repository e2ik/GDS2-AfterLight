using System;
using System.Collections.Generic;

public interface IInventoryService
{
    // Escape hatch for event-driven UI that needs the concrete manager.
    PlayerInventoryManager Inventory { get; }

    InventorySaveData ToSaveData();
    bool RemoveItem(object item);
    event Action OnInventoryChanged;
    PlayerInventorySO CurrentInventory { get; }
}