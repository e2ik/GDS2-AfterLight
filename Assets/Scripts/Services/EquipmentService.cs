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
    public GearInstance GetEquippedGear(EGearSlot slot) => _equipment.GetEquippedGear(slot);
    public System.Collections.Generic.IReadOnlyDictionary<EGearSlot, GearInstance> EquippedGear => _equipment.EquippedGear;
    public bool IsWeaponEquipped(WeaponInstance weapon) => _equipment.IsWeaponEquipped(weapon);
    public bool IsGearEquipped(GearInstance gear) => _equipment.IsGearEquipped(gear);
    public bool IsGemEquipped(SecondaryGemInstance gem) => _equipment.IsGemEquipped(gem);
    public PrimaryGemBehaviourDefinition SpecialAttackDef => _equipment.SpecialAttackDef;
    public AttackContext GetModifiedAttackContext(bool isAttack) => _equipment.GetModifiedAttackContext(isAttack);
    public event Action OnEquipmentChanged { add => _equipment.OnEquipmentChanged += value; remove => _equipment.OnEquipmentChanged -= value; }
}