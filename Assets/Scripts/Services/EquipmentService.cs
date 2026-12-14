using System;
using System.Collections.Generic;

public sealed class EquipmentService : IEquipmentService
{
    private readonly PlayerEquipmentManager _equipment;
    public EquipmentService(PlayerEquipmentManager equipment) { _equipment = equipment; }
    public PlayerEquipmentManager Equipment => _equipment;
    public List<EquippedGearSaveData> GetEquippedGearSaveData() => _equipment.GetEquippedGearSaveData();
    public SecondaryGemInstance SecondaryGem => _equipment.SecondaryGem;
    public WeaponInstance EquippedWeapon => _equipment.EquippedWeapon;
    public string GetEquippedPrimaryGemID() => _equipment.GetEquippedPrimaryGemID();
}