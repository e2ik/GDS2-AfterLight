using UnityEngine;

public class EquipmentDisplay : MonoBehaviour
{
    [Header("Gear Slots")]
    [SerializeField] private EquipmentSlot bodySlot;
    [SerializeField] private EquipmentSlot bootsSlot;
    [SerializeField] private EquipmentSlot weaponSlot;
    [SerializeField] private EquipmentSlot primarySlot;
    [SerializeField] private EquipmentSlot secondarySlot;

    private PlayerEquipmentManager equipmentManager;

    private void OnEnable()
    {
        if (equipmentManager == null && Services.TryGet(out IEquipmentService svc) && svc.Equipment != null)
            equipmentManager = svc.Equipment;

        if (equipmentManager == null)
        {
            equipmentManager = Object.FindFirstObjectByType<PlayerEquipmentManager>();
        }

        if (equipmentManager != null)
        {
            equipmentManager.OnEquipmentChanged -= RefreshEquipmentUI;
            equipmentManager.OnEquipmentChanged += RefreshEquipmentUI;
            RefreshEquipmentUI();
        }
    }

    private void OnDisable()
    {
        UnbindManager();
    }

    private void OnDestroy()
    {
        UnbindManager();
    }

    public void RegisterEquipmentManager(PlayerEquipmentManager manager)
    {
        UnbindManager();

        equipmentManager = manager;

        if (equipmentManager != null && gameObject.activeInHierarchy)
        {
            equipmentManager.OnEquipmentChanged += RefreshEquipmentUI;
            RefreshEquipmentUI();
        }
    }

    private void UnbindManager()
    {
        if (equipmentManager != null)
        {
            equipmentManager.OnEquipmentChanged -= RefreshEquipmentUI;
        }
    }

    public void RefreshEquipmentUI()
    {
        if (equipmentManager == null)
        {
            if (Services.TryGet(out IEquipmentService svc) && svc.Equipment != null)
                equipmentManager = svc.Equipment;
            else
                equipmentManager = Object.FindFirstObjectByType<PlayerEquipmentManager>();
            if (equipmentManager == null) return;
        }

        GearInstance bodyGear = equipmentManager.GetEquippedGear(EGearSlot.Armor);
        UpdateGearSlotUI(bodySlot, bodyGear);

        GearInstance bootsGear = equipmentManager.GetEquippedGear(EGearSlot.Boots);
        UpdateGearSlotUI(bootsSlot, bootsGear);

        if (weaponSlot != null)
        {
            WeaponInstance weapon = equipmentManager.EquippedWeapon;
            if (weapon != null && !string.IsNullOrEmpty(weapon.InstTemplateID))
            {
                var def = GameDatabase.GetWeaponTemplateFromID(weapon.InstTemplateID);
                if (def != null)
                {
                    weaponSlot.DisplayItem(def.UISprite, def.UIName, weapon.Rarity);
                    weaponSlot.SetItem(weapon);
                }
                else
                {
                    weaponSlot.ClearSlot();
                }
            }
            else
            {
                weaponSlot.ClearSlot();
            }
        }

        if (primarySlot != null)
        {
            PrimaryGemBehaviourDefinition primary = equipmentManager.SpecialAttackDef;
            if (primary != null)
            {
                primarySlot.DisplayItem(primary.UISprite, primary.UIName);
                primarySlot.SetItem(FindPrimaryInstance(primary));
            }
            else
            {
                primarySlot.ClearSlot();
            }
        }

        if (secondarySlot != null)
        {
            SecondaryGemInstance gem = equipmentManager.SecondaryGem;
            if (gem != null && !string.IsNullOrEmpty(gem.InstTemplateID))
            {
                var def = GameDatabase.GetSecondaryTemplateFromID(gem.InstTemplateID);
                if (def != null)
                {
                    secondarySlot.DisplayItem(def.UISprite, def.UIName, gem.Rarity);
                    secondarySlot.SetItem(gem);
                }
                else
                {
                    secondarySlot.ClearSlot();
                }
            }
            else
            {
                secondarySlot.ClearSlot();
            }
        }
    }

    private void UpdateGearSlotUI(EquipmentSlot slotUI, GearInstance gear)
    {
        if (slotUI == null) return;

        if (gear != null && !string.IsNullOrEmpty(gear.InstTemplateID))
        {
            var def = GameDatabase.GetGearTemplateFromID(gear.InstTemplateID);
            if (def != null)
            {
                slotUI.DisplayItem(def.UISprite, def.UIName, gear.Rarity);
                slotUI.SetItem(gear);
                return;
            }
        }

        slotUI.ClearSlot();
    }

    private static PrimaryGemInstance FindPrimaryInstance(PrimaryGemBehaviourDefinition def)
    {
        if (!Services.TryGet(out IInventoryService inv) || inv.Inventory == null) return null;
        PlayerInventorySO inventory = inv.Inventory.currentInventory;
        if (inventory == null || inventory.PrimaryGems == null) return null;

        foreach (PrimaryGemInstance gem in inventory.PrimaryGems)
        {
            if (gem != null && GameDatabase.GetPrimaryTemplateFromID(gem.InstTemplateID) == def)
                return gem;
        }

        return null;
    }
}