public sealed class NullInventoryService : IInventoryService
{
    public static readonly NullInventoryService Instance = new NullInventoryService();
    private NullInventoryService() { }
    public PlayerInventoryManager Inventory => null;
}