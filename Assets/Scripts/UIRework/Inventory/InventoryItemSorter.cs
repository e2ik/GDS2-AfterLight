using System;
using System.Collections.Generic;
using UnityEngine;

// Collects and sorts inventory display entries; pure data logic, no UI.
public static class InventoryItemSorter
{
    public struct HideEquippedFlags
    {
        public bool Gear, Weapons, Gems, Skills;
    }

    public readonly struct DisplayItem
    {
        public readonly object Item;
        public readonly int PickupOrder;
        public readonly string GroupKey;
        public readonly int GroupSortOrder;
        public readonly int RarityRank;
        public readonly bool IsEquipped;
        public readonly bool IsNew;

        public DisplayItem(object item, int pickupOrder, string groupKey, int groupSortOrder, int rarityRank, bool isEquipped)
        {
            Item = item;
            IsNew = GetIsNew(item);
            PickupOrder = pickupOrder;
            GroupKey = groupKey;
            GroupSortOrder = groupSortOrder;
            RarityRank = rarityRank;
            IsEquipped = isEquipped;
        }
    }

    public static void Collect<T>(IEquipmentService eq, List<T> items, Func<T, int> pickupOrderSelector, bool include, HideEquippedFlags flags, List<DisplayItem> into) where T : class
    {
        if (!include || items == null) return;

        foreach (T item in items)
        {
            if (item == null) continue;

            DisplayItem entry = Build(eq, item, pickupOrderSelector(item));
            if (IsHiddenEquipped(entry, flags)) continue;

            into.Add(entry);
        }
    }

    public static void CollectLore(List<LoreItemInstance> items, bool include, List<DisplayItem> into)
    {
        if (!include || items == null) return;

        Dictionary<string, LoreSetDisplayInfo> sets = new Dictionary<string, LoreSetDisplayInfo>();

        foreach (LoreItemInstance instance in items)
        {
            if (instance == null) continue;

            LoreItemDefinition def = GameDatabase.GetLoreItemTemplateFromID(instance.InstItemID);

            if (def == null || def.TotalPieces <= 1)
            {
                into.Add(new DisplayItem(instance, instance.PickupOrder, "Lore", def != null ? def.SortOrder : 0, -1, false));
                continue;
            }

            string setID = def.EffectiveSetID;

            if (!sets.TryGetValue(setID, out LoreSetDisplayInfo info))
            {
                info = new LoreSetDisplayInfo { SetID = setID, TotalPieces = Mathf.Max(1, def.TotalPieces) };
                sets[setID] = info;
            }

            info.OwnedInstances.Add(instance);

            LoreItemDefinition repDef = info.RepresentativeInstance != null
                ? GameDatabase.GetLoreItemTemplateFromID(info.RepresentativeInstance.InstItemID)
                : null;

            if (info.RepresentativeInstance == null || (repDef != null && def.PieceIndex < repDef.PieceIndex))
            {
                info.RepresentativeInstance = instance;
            }
        }

        foreach (LoreSetDisplayInfo info in sets.Values)
        {
            LoreItemDefinition repDef = GameDatabase.GetLoreItemTemplateFromID(info.RepresentativeInstance.InstItemID);

            int earliestPickupOrder = info.OwnedInstances[0].PickupOrder;
            foreach (LoreItemInstance owned in info.OwnedInstances)
            {
                if (owned.PickupOrder < earliestPickupOrder) earliestPickupOrder = owned.PickupOrder;
            }

            into.Add(new DisplayItem(info, earliestPickupOrder, "Lore", repDef != null ? repDef.SortOrder : 0, -1, false));
        }
    }

    public static DisplayItem Build(IEquipmentService eq, object item, int pickupOrder)
    {
        switch (item)
        {
            case WeaponInstance weapon:
                {
                    WeaponDefinition def = GameDatabase.GetWeaponTemplateFromID(weapon.InstTemplateID);
                    bool equipped = eq != null && eq.IsWeaponEquipped(weapon);
                    return new DisplayItem(item, pickupOrder, "Weapon", def != null ? def.SortOrder : 0, (int)weapon.Rarity, equipped);
                }
            case GearInstance gear:
                {
                    GearDefinition def = GameDatabase.GetGearTemplateFromID(gear.InstTemplateID);
                    bool equipped = eq != null && eq.IsGearEquipped(gear);
                    string groupKey = def != null ? $"Slot:{def.Slot}" : "Slot:Unknown";
                    return new DisplayItem(item, pickupOrder, groupKey, def != null ? def.SortOrder : 0, (int)gear.Rarity, equipped);
                }
            case PrimaryGemInstance primary:
                {
                    PrimaryGemBehaviourDefinition def = GameDatabase.GetPrimaryTemplateFromID(primary.InstTemplateID);
                    bool equipped = eq != null && !string.IsNullOrEmpty(primary.InstTemplateID)
                        && primary.InstTemplateID == eq.GetEquippedPrimaryGemID();
                    string groupKey = $"Primary:{primary.InstTemplateID}";
                    return new DisplayItem(item, pickupOrder, groupKey, def != null ? def.SortOrder : 0, -1, equipped);
                }
            case SecondaryGemInstance secondary:
                {
                    SecondaryGemBehaviourDefinition def = GameDatabase.GetSecondaryTemplateFromID(secondary.InstTemplateID);
                    bool equipped = eq != null && eq.IsGemEquipped(secondary);
                    string groupKey = $"Secondary:{secondary.InstTemplateID}";
                    return new DisplayItem(item, pickupOrder, groupKey, def != null ? def.SortOrder : 0, (int)secondary.Rarity, equipped);
                }
            case KeyInstance key:
                {
                    KeyDefinition def = GameDatabase.GetKeyTemplateFromID(key.InstItemID);
                    return new DisplayItem(item, pickupOrder, "Key", def != null ? def.SortOrder : 0, -1, false);
                }
            case LoreItemInstance lore:
                {
                    LoreItemDefinition def = GameDatabase.GetLoreItemTemplateFromID(lore.InstItemID);
                    return new DisplayItem(item, pickupOrder, "Lore", def != null ? def.SortOrder : 0, -1, false);
                }
            default:
                return new DisplayItem(item, pickupOrder, "Unknown", 0, -1, false);
        }
    }

    public static bool IsHiddenEquipped(DisplayItem entry, HideEquippedFlags flags)
    {
        if (!entry.IsEquipped) return false;

        switch (entry.Item)
        {
            case GearInstance _: return flags.Gear;
            case WeaponInstance _: return flags.Weapons;
            case SecondaryGemInstance _: return flags.Gems;
            case PrimaryGemInstance _: return flags.Skills;
            default: return false;
        }
    }

    public static bool GetIsNew(object item)
    {
        return item switch
        {
            SecondaryGemInstance gem => gem.IsNew,
            GearInstance gear => gear.IsNew,
            PrimaryGemInstance primary => primary.IsNew,
            WeaponInstance weapon => weapon.IsNew,
            KeyInstance key => key.IsNew,
            LoreItemInstance lore => lore.IsNew,
            LoreSetDisplayInfo loreSet => loreSet.OwnedInstances != null && loreSet.OwnedInstances.Exists(i => i.IsNew),
            _ => false
        };
    }

    public static void Sort(List<DisplayItem> displayItems)
    {
        Dictionary<string, int> groupOrder = new Dictionary<string, int>();
        foreach (DisplayItem entry in displayItems)
        {
            if (!groupOrder.TryGetValue(entry.GroupKey, out int existing) || entry.GroupSortOrder < existing)
            {
                groupOrder[entry.GroupKey] = entry.GroupSortOrder;
            }
        }

        displayItems.Sort((a, b) =>
        {
            int newCompare = (b.IsNew ? 1 : 0).CompareTo(a.IsNew ? 1 : 0);
            if (newCompare != 0) return newCompare;

            int equippedCompare = (b.IsEquipped ? 1 : 0).CompareTo(a.IsEquipped ? 1 : 0);
            if (equippedCompare != 0) return equippedCompare;

            int groupOrderCompare = groupOrder[a.GroupKey].CompareTo(groupOrder[b.GroupKey]);
            if (groupOrderCompare != 0) return groupOrderCompare;

            int groupKeyCompare = string.CompareOrdinal(a.GroupKey, b.GroupKey);
            if (groupKeyCompare != 0) return groupKeyCompare;

            int rarityCompare = b.RarityRank.CompareTo(a.RarityRank);
            if (rarityCompare != 0) return rarityCompare;

            return a.PickupOrder.CompareTo(b.PickupOrder);
        });
    }
}