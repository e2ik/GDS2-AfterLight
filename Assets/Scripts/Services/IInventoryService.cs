using System;
using System.Collections.Generic;

public interface IInventoryService
{
    // Escape hatch for event-driven UI that needs the concrete manager.
    PlayerInventoryManager Inventory { get; }

    InventorySaveData ToSaveData();
    PlayerInventorySO CurrentInventory { get; }
}