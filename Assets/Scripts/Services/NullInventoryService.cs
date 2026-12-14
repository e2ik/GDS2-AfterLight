using System;
using System.Collections.Generic;

public sealed class NullInventoryService : IInventoryService
{
    public static readonly NullInventoryService Instance = new NullInventoryService();
    private NullInventoryService() { }
    public PlayerInventoryManager Inventory => null;
    public InventorySaveData ToSaveData() => new InventorySaveData();
    public bool RemoveItem(object item) => false;
    public event Action OnInventoryChanged { add { } remove { } }
    public PlayerInventorySO CurrentInventory => null;
}