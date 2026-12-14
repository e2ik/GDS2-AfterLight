using System;
using System.Collections.Generic;

public sealed class InventoryService : IInventoryService
{
    private readonly PlayerInventoryManager _inventory;
    public InventoryService(PlayerInventoryManager inventory) { _inventory = inventory; }
    public PlayerInventoryManager Inventory => _inventory;
    public InventorySaveData ToSaveData() => _inventory.ToSaveData();
    public PlayerInventorySO CurrentInventory => _inventory.currentInventory;
}