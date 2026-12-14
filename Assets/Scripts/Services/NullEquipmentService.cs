public sealed class NullEquipmentService : IEquipmentService
{
    public static readonly NullEquipmentService Instance = new NullEquipmentService();
    private NullEquipmentService() { }
    public PlayerEquipmentManager Equipment => null;
}