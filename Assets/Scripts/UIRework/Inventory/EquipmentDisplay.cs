using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EquipmentDisplay : MonoBehaviour
{
    [Header("Gear Slots")]
    [SerializeField] private EquipmentSlot bodySlot;
    [SerializeField] private EquipmentSlot bootsSlot;
    [SerializeField] private EquipmentSlot weaponSlot;
    [SerializeField] private EquipmentSlot primarySlot;
    [SerializeField] private EquipmentSlot secondarySlot;

    private IEquipmentService Eq => Services.Get<IEquipmentService>();

    private void OnEnable()
    {
        BindService();
        RefreshEquipmentUI();
        StartCoroutine(RebindAfterServiceSwap());
    }

    private void OnDisable() => UnbindManager();

    private void OnDestroy() => UnbindManager();

    private IEnumerator RebindAfterServiceSwap()
    {
        IEquipmentService bound = null;
        while (isActiveAndEnabled)
        {
            yield return new WaitForSecondsRealtime(0.25f);
            if (!isActiveAndEnabled) yield break;

            IEquipmentService current = Eq;
            if (ReferenceEquals(current, bound)) continue;

            bound = current;
            BindService();
            RefreshEquipmentUI();
        }
    }

    private void BindService()
    {
        if (Services.TryGet(out IEquipmentService svc))
        {
            svc.OnEquipmentChanged -= RefreshEquipmentUI;
            svc.OnEquipmentChanged += RefreshEquipmentUI;
        }
    }

    private void UnbindManager()
    {
        if (Services.TryGet(out IEquipmentService svc))
            svc.OnEquipmentChanged -= RefreshEquipmentUI;
    }

    public void RefreshEquipmentUI()
    {
        IEquipmentService eq = Eq;
        if (eq == null) return;

        RenderSlot(bodySlot, eq.GetEquippedGear(EGearSlot.Armor));
        RenderSlot(bootsSlot, eq.GetEquippedGear(EGearSlot.Boots));
        RenderSlot(weaponSlot, eq.EquippedWeapon);
        RenderSlot(primarySlot, FindPrimaryInstance(eq.SpecialAttackDef), eq.SpecialAttackDef);
        RenderSlot(secondarySlot, eq.SecondaryGem);
    }

    private static void RenderSlot(EquipmentSlot slot, object instance, InventoryItemBase def = null)
    {
        if (slot == null) return;

        if (def == null)
        {
            if (instance == null || string.IsNullOrEmpty(GetTemplateID(instance)))
            {
                slot.ClearSlot();
                return;
            }
            def = ItemActionFactory.GetDefinition(instance);
        }

        if (def == null)
        {
            slot.ClearSlot();
            return;
        }

        slot.DisplayItem(def.UISprite, def.UIName, GetRarity(instance));
        slot.SetItem(instance);
    }

    private static string GetTemplateID(object item) => item switch
    {
        WeaponInstance w => w.InstTemplateID,
        GearInstance g => g.InstTemplateID,
        SecondaryGemInstance s => s.InstTemplateID,
        PrimaryGemInstance p => p.InstTemplateID,
        _ => null
    };

    private static ERarity? GetRarity(object item) => item switch
    {
        WeaponInstance w => w.Rarity,
        GearInstance g => g.Rarity,
        SecondaryGemInstance s => s.Rarity,
        _ => null
    };

    private static PrimaryGemInstance FindPrimaryInstance(PrimaryGemBehaviourDefinition def)
    {
        if (!Services.TryGet(out IInventoryService inv) || inv.CurrentInventory == null) return null;
        List<PrimaryGemInstance> gems = inv.CurrentInventory.PrimaryGems;
        if (gems == null) return null;

        foreach (PrimaryGemInstance gem in gems)
        {
            if (gem != null && GameDatabase.GetPrimaryTemplateFromID(gem.InstTemplateID) == def)
                return gem;
        }

        return null;
    }
}