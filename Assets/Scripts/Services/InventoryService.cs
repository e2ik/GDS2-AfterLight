using System;
using System.Collections.Generic;

public sealed class InventoryService : IInventoryService
{
    private readonly PlayerInventoryManager _inventory;
    public InventoryService(PlayerInventoryManager inventory) { _inventory = inventory; }
    public PlayerInventoryManager Inventory => _inventory;
    public InventorySaveData ToSaveData() => _inventory.ToSaveData();
    public bool RemoveItem(object item) => _inventory.RemoveItem(item);
    public event Action OnInventoryChanged { add => _inventory.OnInventoryChanged += value; remove => _inventory.OnInventoryChanged -= value; }
    public PlayerInventorySO CurrentInventory => _inventory.currentInventory;
}