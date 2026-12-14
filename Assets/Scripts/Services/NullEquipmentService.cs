using System.Collections.Generic;

public sealed class NullEquipmentService : IEquipmentService
{
    public static readonly NullEquipmentService Instance = new NullEquipmentService();
    private NullEquipmentService() { }
    public PlayerEquipmentManager Equipment => null;
    public List<EquippedGearSaveData> GetEquippedGearSaveData() => new List<EquippedGearSaveData>();
    public SecondaryGemInstance SecondaryGem => null;
    public WeaponInstance EquippedWeapon => null;
    public string GetEquippedPrimaryGemID() => null;
}