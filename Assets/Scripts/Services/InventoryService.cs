using System;

public sealed class InventoryService : IInventoryService
{
    private readonly PlayerInventoryManager _inventory;
    public InventoryService(PlayerInventoryManager inventory) { _inventory = inventory; }
    public PlayerInventoryManager Inventory => _inventory;
}