using System;
using System.Collections.Generic;

public interface IEquipmentService
{
    // Escape hatch for event-driven UI that needs the concrete manager.
    PlayerEquipmentManager Equipment { get; }

    List<EquippedGearSaveData> GetEquippedGearSaveData();
    SecondaryGemInstance SecondaryGem { get; }
    WeaponInstance EquippedWeapon { get; }
    string GetEquippedPrimaryGemID();
    GearInstance GetEquippedGear(EGearSlot slot);
    System.Collections.Generic.IReadOnlyDictionary<EGearSlot, GearInstance> EquippedGear { get; }
    bool IsWeaponEquipped(WeaponInstance weapon);
    bool IsGearEquipped(GearInstance gear);
    bool IsGemEquipped(SecondaryGemInstance gem);
    PrimaryGemBehaviourDefinition SpecialAttackDef { get; }
    AttackContext GetModifiedAttackContext(bool isAttack);
    event Action OnEquipmentChanged;
}