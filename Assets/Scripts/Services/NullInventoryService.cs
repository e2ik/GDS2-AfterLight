using System.Collections.Generic;

public sealed class NullInventoryService : IInventoryService
{
    public static readonly NullInventoryService Instance = new NullInventoryService();
    private NullInventoryService() { }
    public PlayerInventoryManager Inventory => null;
    public InventorySaveData ToSaveData() => new InventorySaveData();
    public PlayerInventorySO CurrentInventory => null;
}