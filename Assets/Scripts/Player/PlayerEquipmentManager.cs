using System;
using System.Collections.Generic;
using UnityEngine;

public class PlayerEquipmentManager : MonoBehaviour
{
    [System.Serializable]
    public struct GearSlotDebugView
    {
        public EGearSlot Slot;
        public GearInstance EquippedGear;
    }

    [Header("Starting Loadout")]
    [SerializeField] private WeaponDefinition startingWeapon;
    [SerializeField] private ERarity startingWeaponRarity = ERarity.Common;
    [SerializeField] private SecondaryGemBehaviourDefinition startingSecondaryGem; // this is testing only

    [Header("Equipped Items")]
    [SerializeField] private WeaponInstance equippedWeapon;
    [SerializeField] private PrimaryGemBehaviourDefinition specialAttackDef;
    [SerializeField] private SecondaryGemInstance secondaryGem = new SecondaryGemInstance();

    [Header("Equip Sounds")]
    [SerializeField] private FMODUnity.EventReference equipSound;
    [SerializeField] private FMODUnity.EventReference weaponEquipSound;
    [SerializeField] private FMODUnity.EventReference gearEquipSound;
    [SerializeField] private FMODUnity.EventReference skillEquipSound;
    [SerializeField] private FMODUnity.EventReference gemEquipSound;

    [Header("Inspector Debug View (Read-Only)")]
    [SerializeField] private List<GearSlotDebugView> equippedGearDebug = new List<GearSlotDebugView>();

    private Dictionary<EGearSlot, GearInstance> equippedGear = new Dictionary<EGearSlot, GearInstance>();
    private PlayerCombatController combatController;
    private PlayerInventoryManager inventory;
    private PlayerStats playerStats;
    private PlayerController playerController;

    public WeaponInstance EquippedWeapon => equippedWeapon;
    public PrimaryGemBehaviourDefinition SpecialAttackDef => specialAttackDef;
    public SecondaryGemInstance SecondaryGem => secondaryGem;
    public IReadOnlyDictionary<EGearSlot, GearInstance> EquippedGear => equippedGear;

    public event System.Action OnEquipmentChanged;

    private void Awake()
    {
        combatController = GetComponent<PlayerCombatController>();
        inventory = GetComponent<PlayerInventoryManager>();
        playerStats = GetComponent<PlayerStats>();
        playerController = GetComponent<PlayerController>();
        InitializeGearSlots();
    }

    private void OnEnable()
    {
        Services.Register<IEquipmentService>(new EquipmentService(this));
        OnEquipmentChanged?.Invoke();
    }
    private void OnDisable() => Services.Register<IEquipmentService>(NullEquipmentService.Instance);

    private void InitializeGearSlots()
    {
        foreach (EGearSlot gearType in Enum.GetValues(typeof(EGearSlot)))
        {
            if (!equippedGear.ContainsKey(gearType))
            {
                equippedGear.Add(gearType, null);
            }
        }
        UpdateDebugView();
    }

    public void RegisterInspectorAssignedStartingGear()
    {
        if (inventory == null) return;

        if (specialAttackDef != null)
            inventory.AddItemToInventory(specialAttackDef.CreateInstance());

        TryEquipStartingWeapon();

        // test only
        if (startingSecondaryGem != null && IsSecondaryGemSlotEmpty())
        {
            EquipSecondaryGem(startingSecondaryGem.CreateInstance(startingWeaponRarity));
        }
    }

    public bool TryEquipStartingWeapon()
    {
        if (equippedWeapon != null) return false;
        if (startingWeapon == null || inventory == null) return false;

        WeaponInstance startingInstance = startingWeapon.CreateInstance(startingWeaponRarity);
        inventory.AddItemToInventory(startingInstance);
        EquipWeapon(startingInstance);
        return true;
    }

    public bool IsGemEquipped(SecondaryGemInstance gem)
    {
        if (gem == null || secondaryGem == null) return false;

        if (secondaryGem == gem) return true;

        if (!string.IsNullOrEmpty(secondaryGem.InstanceGUID) && !string.IsNullOrEmpty(gem.InstanceGUID))
        {
            return secondaryGem.InstanceGUID == gem.InstanceGUID;
        }

        return false;
    }

    public bool IsGearEquipped(GearInstance gear)
    {
        if (gear == null || string.IsNullOrEmpty(gear.InstTemplateID)) return false;

        var def = GameDatabase.GetGearTemplateFromID(gear.InstTemplateID);
        if (def != null && equippedGear.TryGetValue(def.Slot, out GearInstance equippedItem))
        {
            if (equippedItem == null) return false;

            if (equippedItem == gear) return true;

            if (!string.IsNullOrEmpty(equippedItem.InstanceGUID) && !string.IsNullOrEmpty(gear.InstanceGUID))
            {
                return equippedItem.InstanceGUID == gear.InstanceGUID;
            }
        }

        return false;
    }

    public bool IsWeaponEquipped(WeaponInstance weapon)
    {
        if (weapon == null || equippedWeapon == null) return false;

        if (equippedWeapon == weapon) return true;

        if (!string.IsNullOrEmpty(equippedWeapon.InstanceGUID) && !string.IsNullOrEmpty(weapon.InstanceGUID))
        {
            return equippedWeapon.InstanceGUID == weapon.InstanceGUID;
        }

        return false;
    }

    public void PlayEquipSound(object item)
    {
        FMODUnity.EventReference sound = item switch
        {
            WeaponInstance => weaponEquipSound,
            GearInstance => gearEquipSound,
            PrimaryGemInstance => skillEquipSound,
            SecondaryGemInstance => gemEquipSound,
            _ => equipSound
        };

        if (sound.IsNull) sound = equipSound;
        if (sound.IsNull) return;

        GameUI.UISFXWatcher.SuppressSelectSound();
        AudioManager.PlaySFX(sound, this);
    }

    public bool IsWeaponSlotEmpty() => equippedWeapon == null;

    public bool IsSpecialAttackSlotEmpty() => specialAttackDef == null;

    public bool IsSecondaryGemSlotEmpty() =>
        secondaryGem == null || string.IsNullOrEmpty(secondaryGem.InstTemplateID);

    public bool IsGearSlotEmpty(EGearSlot slot) => GetEquippedGear(slot) == null;

    public void EquipWeapon(WeaponInstance newWeapon)
    {
        equippedWeapon = newWeapon;
        OnEquipmentChanged?.Invoke();
    }

    public void EquipSpecialAttack(PrimaryGemBehaviourDefinition newSpecial)
    {
        specialAttackDef = newSpecial;
        OnEquipmentChanged?.Invoke();
    }

    public string GetEquippedPrimaryGemID()
    {
        return specialAttackDef != null ? specialAttackDef.ItemID : string.Empty;
    }

    public bool EquipSpecialAttackByID(string itemID)
    {
        if (string.IsNullOrEmpty(itemID))
        {
            ClearSpecialAttack();
            return true;
        }

        PrimaryGemBehaviourDefinition def = GameDatabase.GetPrimaryTemplateFromID(itemID);
        if (def == null) return false;

        EquipSpecialAttack(def);
        return true;
    }

    public void EquipSecondaryGem(SecondaryGemInstance newGem)
    {
        secondaryGem = newGem;
        OnEquipmentChanged?.Invoke();
    }

    public void ClearWeapon()
    {
        equippedWeapon = null;
        OnEquipmentChanged?.Invoke();
    }

    public void ClearSpecialAttack()
    {
        specialAttackDef = null;
        OnEquipmentChanged?.Invoke();
    }

    public void ClearSecondaryGem()
    {
        secondaryGem = new SecondaryGemInstance();
        OnEquipmentChanged?.Invoke();
    }

    public void EquipGear(EGearSlot gearType, GearInstance newGear)
    {
        equippedGear[gearType] = newGear;
        UpdateDebugView();
        OnEquipmentChanged?.Invoke();
        // Debug.Log($"[EquipmentManager] Equipped {gearType}: {newGear?.InstTemplateID ?? "None"}");
    }

    public void ClearGear(EGearSlot gearType)
    {
        if (equippedGear.ContainsKey(gearType))
        {
            equippedGear[gearType] = null;
            UpdateDebugView();
            OnEquipmentChanged?.Invoke();
        }
    }

    public GearInstance GetEquippedGear(EGearSlot gearType)
    {
        return equippedGear.TryGetValue(gearType, out GearInstance gear) ? gear : null;
    }

    public void ClearAllGear()
    {
        foreach (EGearSlot gearType in Enum.GetValues(typeof(EGearSlot)))
        {
            equippedGear[gearType] = null;
        }
        UpdateDebugView();
        OnEquipmentChanged?.Invoke();
    }

    private void UpdateDebugView()
    {
        equippedGearDebug.Clear();
        foreach (var kvp in equippedGear)
        {
            equippedGearDebug.Add(new GearSlotDebugView
            {
                Slot = kvp.Key,
                EquippedGear = kvp.Value
            });
        }
    }

    public List<EquippedGearSaveData> GetEquippedGearSaveData()
    {
        List<EquippedGearSaveData> saveDataList = new List<EquippedGearSaveData>();

        foreach (var pair in equippedGear)
        {
            if (pair.Value != null)
            {
                saveDataList.Add(new EquippedGearSaveData
                {
                    slot = pair.Key,
                    gearData = pair.Value
                });
            }
        }

        return saveDataList;
    }

    public void LoadEquippedGearSaveData(List<EquippedGearSaveData> savedGear)
    {
        ClearAllGear();

        if (savedGear == null) return;

        foreach (EquippedGearSaveData entry in savedGear)
        {
            if (entry != null && entry.gearData != null)
            {
                if (string.IsNullOrEmpty(entry.gearData.InstanceGUID))
                {
                    entry.gearData.InstanceGUID = System.Guid.NewGuid().ToString();
                }

                EquipGear(entry.slot, entry.gearData);
            }
        }
        OnEquipmentChanged?.Invoke();
    }

    public AttackContext GetModifiedAttackContext(bool isAttack) //true = attack, false = skill
    {
        float scaledAttackDamage = combatController != null ? combatController.GetScaledAttackDamage() : 0f;

        float totalCrit = (equippedWeapon != null ? equippedWeapon.InstRolledCrit : 0f) + (playerStats != null ? playerStats.TotalCrit : 0f);

        AttackContext context = new AttackContext
        {
            PlayerGO = gameObject,
            PlayerController = playerController,
            Combat = combatController,
            BaseAttackDamage = scaledAttackDamage,
            BaseAttackCrit = totalCrit,
            BaseAttackRange = equippedWeapon != null ? equippedWeapon.InstRolledRange : 0f,
            Runner = this,
            OriginPoint = gameObject.transform.position
        };

        if (secondaryGem == null || string.IsNullOrEmpty(secondaryGem.InstTemplateID)) return context;
        
        SecondaryGemBehaviourDefinition secondaryDef = GameDatabase.GetSecondaryTemplateFromID(secondaryGem.InstTemplateID);
        if (secondaryDef == null) return context;
        if((isAttack && secondaryDef.GemType == SGemType.Attack) || (!isAttack && secondaryDef.GemType == SGemType.Skill)) 
            secondaryDef.Modify(ref context, secondaryGem);

        return context;
    }
}
