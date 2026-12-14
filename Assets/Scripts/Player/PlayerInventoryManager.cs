using System.Linq;
using System.Collections.Generic;
using UnityEngine;

public class PlayerInventoryManager : MonoBehaviour
{
    public PlayerInventorySO currentInventory;
    public System.Action OnInventoryChanged;

    private int nextPickupOrder = 0;

    private void OnEnable() => Services.Register<IInventoryService>(new InventoryService(this));
    private void OnDisable() => Services.Register<IInventoryService>(NullInventoryService.Instance);

    private void Start()
    {
        Player player = GetComponent<Player>();

        InventoryDisplay invDisplay = Object.FindFirstObjectByType<InventoryDisplay>();
        if (invDisplay != null)
        {
            invDisplay.RegisterInventoryManager(this);
        }

        PlayerEquipmentManager equipManager = GetComponent<PlayerEquipmentManager>();
        EquipmentDisplay equipDisplay = Object.FindFirstObjectByType<EquipmentDisplay>();
        if (equipDisplay != null && equipManager != null)
        {
            equipDisplay.RegisterEquipmentManager(equipManager);
        }

        PlayerStatsDisplay statsDisplay = Object.FindFirstObjectByType<PlayerStatsDisplay>();
        if (statsDisplay != null && player != null)
        {
            statsDisplay.RegisterPlayer(player);
        }
    }

    private bool AddToList<T>(ref List<T> list, T item, System.Action<T, int> setPickupOrder, int currentCombinedCount, int cap, bool bypassCap = false) where T : class
    {
        if (item == null || currentInventory == null) return false;

        if (!bypassCap && currentCombinedCount >= cap) return false;

        if (list == null)
            list = new List<T>();

        setPickupOrder(item, nextPickupOrder++);
        list.Add(item);
        Services.Get<ISaveService>().SaveInventory(ToSaveData());

        OnInventoryChanged?.Invoke();
        return true;
    }

    public bool AddItemToInventory(SecondaryGemInstance item) =>
        AddToList(ref currentInventory.SecondaryGems, item, (i, order) => i.PickupOrder = order,
            currentInventory.SecondaryGems?.Count ?? 0, currentInventory.MaxSecondaryGems);

    public bool AddItemToInventory(GearInstance item) =>
        AddToList(ref currentInventory.GearInstances, item, (i, order) => i.PickupOrder = order,
            GetWeaponsAndGearCount(), currentInventory.MaxWeaponsAndGear);

    public bool AddItemToInventory(PrimaryGemInstance item) =>
        AddToList(ref currentInventory.PrimaryGems, item, (i, order) => i.PickupOrder = order,
            currentInventory.PrimaryGems?.Count ?? 0, currentInventory.MaxPrimaryGems);

    public bool AddItemToInventory(WeaponInstance item) =>
        AddToList(ref currentInventory.Weapons, item, (i, order) => i.PickupOrder = order,
            GetWeaponsAndGearCount(), currentInventory.MaxWeaponsAndGear);

    public bool AddItemToInventory(KeyInstance item) =>
        AddToList(ref currentInventory.KeyInstances, item, (i, order) => i.PickupOrder = order,
            GetSpecialCount(), currentInventory.MaxSpecial);

    public bool AddItemToInventory(LoreItemInstance item)
    {
        if (item == null || currentInventory == null) return false;

        string setID = GetLoreSetID(item);
        bool alreadyOwnsSet = OwnsAnyPieceOfSet(setID);

        return AddToList(ref currentInventory.LoreItemInstances, item, (i, order) => i.PickupOrder = order,
            GetSpecialCount(), currentInventory.MaxSpecial, bypassCap: alreadyOwnsSet);
    }

    private int GetWeaponsAndGearCount() =>
        (currentInventory.GearInstances?.Count ?? 0) + (currentInventory.Weapons?.Count ?? 0);

    private string GetLoreSetID(LoreItemInstance instance)
    {
        LoreItemDefinition def = GameDatabase.GetLoreItemTemplateFromID(instance.InstItemID);
        return def != null ? def.EffectiveSetID : instance.InstItemID;
    }

    private bool OwnsAnyPieceOfSet(string setID)
    {
        if (currentInventory.LoreItemInstances == null || string.IsNullOrEmpty(setID)) return false;
        return currentInventory.LoreItemInstances.Any(i => GetLoreSetID(i) == setID);
    }

    private int GetDistinctLoreSetCount()
    {
        if (currentInventory.LoreItemInstances == null) return 0;
        return currentInventory.LoreItemInstances.Select(GetLoreSetID).Distinct().Count();
    }

    private int GetSpecialCount() =>
        (currentInventory.KeyInstances?.Count ?? 0) + GetDistinctLoreSetCount();

    public bool RemoveItem(object item)
    {
        if (item == null || currentInventory == null) return false;

        bool removed;
        switch (item)
        {
            case SecondaryGemInstance gem:
                removed = RemoveFrom(currentInventory.SecondaryGems, gem, g => g.InstanceGUID);
                break;
            case GearInstance gear:
                removed = RemoveFrom(currentInventory.GearInstances, gear, g => g.InstanceGUID);
                break;
            case PrimaryGemInstance primary:
                removed = RemoveFrom(currentInventory.PrimaryGems, primary, null);
                break;
            case WeaponInstance weapon:
                removed = RemoveFrom(currentInventory.Weapons, weapon, w => w.InstanceGUID);
                break;
            case KeyInstance key:
                removed = RemoveFrom(currentInventory.KeyInstances, key, k => k.InstanceGUID);
                break;
            case LoreItemInstance lore:
                removed = RemoveFrom(currentInventory.LoreItemInstances, lore, l => l.InstanceGUID);
                break;
            default:
                removed = false;
                break;
        }

        if (!removed) return false;

        Services.Get<ISaveService>().SaveInventory(ToSaveData());
        OnInventoryChanged?.Invoke();
        return true;
    }

    private static bool RemoveFrom<T>(List<T> list, T item, System.Func<T, string> guidSelector) where T : class
    {
        if (list == null) return false;
        if (list.Remove(item)) return true;

        string guid = guidSelector != null ? guidSelector(item) : null;
        if (string.IsNullOrEmpty(guid)) return false;

        int index = list.FindIndex(x => guidSelector(x) == guid);
        if (index < 0) return false;

        list.RemoveAt(index);
        return true;
    }

    private static void CopyIfPresent<T>(List<T> source, List<T> destination)
    {
        if (source != null) destination.AddRange(source);
    }

    public InventorySaveData ToSaveData()
    {
        var data = new InventorySaveData();
        if (currentInventory != null)
        {
            CopyIfPresent(currentInventory.SecondaryGems, data.secondaryGems);
            CopyIfPresent(currentInventory.GearInstances, data.gearInstances);
            CopyIfPresent(currentInventory.PrimaryGems, data.primaryGems);
            CopyIfPresent(currentInventory.Weapons, data.weapons);
            CopyIfPresent(currentInventory.KeyInstances, data.keyInstances);
            CopyIfPresent(currentInventory.LoreItemInstances, data.loreItemInstances);
        }
        return data;
    }

    public void LoadFromSaveData(InventorySaveData data)
    {
        if (currentInventory == null) return;

        currentInventory.SecondaryGems?.Clear();
        currentInventory.GearInstances?.Clear();
        currentInventory.PrimaryGems?.Clear();
        currentInventory.Weapons?.Clear();
        currentInventory.KeyInstances?.Clear();
        currentInventory.LoreItemInstances?.Clear();

        if (data == null)
        {
            nextPickupOrder = 0;
            return;
        }

        CopyIfPresent(data.secondaryGems, currentInventory.SecondaryGems);
        CopyIfPresent(data.gearInstances, currentInventory.GearInstances);
        CopyIfPresent(data.primaryGems, currentInventory.PrimaryGems);
        CopyIfPresent(data.weapons, currentInventory.Weapons);
        CopyIfPresent(data.keyInstances, currentInventory.KeyInstances);
        CopyIfPresent(data.loreItemInstances, currentInventory.LoreItemInstances);

        int highestLoadedOrder = -1;
        highestLoadedOrder = Mathf.Max(highestLoadedOrder, HighestOrder(currentInventory.SecondaryGems, g => g.PickupOrder));
        highestLoadedOrder = Mathf.Max(highestLoadedOrder, HighestOrder(currentInventory.GearInstances, g => g.PickupOrder));
        highestLoadedOrder = Mathf.Max(highestLoadedOrder, HighestOrder(currentInventory.PrimaryGems, g => g.PickupOrder));
        highestLoadedOrder = Mathf.Max(highestLoadedOrder, HighestOrder(currentInventory.Weapons, w => w.PickupOrder));
        highestLoadedOrder = Mathf.Max(highestLoadedOrder, HighestOrder(currentInventory.KeyInstances, k => k.PickupOrder));
        highestLoadedOrder = Mathf.Max(highestLoadedOrder, HighestOrder(currentInventory.LoreItemInstances, l => l.PickupOrder));

        nextPickupOrder = highestLoadedOrder + 1;

        OnInventoryChanged?.Invoke();
    }

    private static int HighestOrder<T>(List<T> list, System.Func<T, int> orderSelector)
    {
        return list != null && list.Count > 0 ? list.Max(orderSelector) : -1;
    }
}