using System;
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

    public GearInstance GetEquippedGear(EGearSlot slot) => null;
    private static readonly IReadOnlyDictionary<EGearSlot, GearInstance> EmptyGear = new Dictionary<EGearSlot, GearInstance>();
    public System.Collections.Generic.IReadOnlyDictionary<EGearSlot, GearInstance> EquippedGear => EmptyGear;
    public bool IsWeaponEquipped(WeaponInstance weapon) => false;

    public bool IsGearEquipped(GearInstance gear) => false;

    public bool IsGemEquipped(SecondaryGemInstance gem) => false;

    public PrimaryGemBehaviourDefinition SpecialAttackDef => null;

    public AttackContext GetModifiedAttackContext(bool isAttack) => default;

    public event Action OnEquipmentChanged { add { } remove { } }
}