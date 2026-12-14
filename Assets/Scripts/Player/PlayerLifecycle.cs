using UnityEngine;

// Owns the player instance and its persisted inventory/equipment state; GameManager delegates player lifecycle here.
public class PlayerLifecycle
{
    private readonly GameManager owner;
    private GameObject instance;

    public PlayerLifecycle(GameManager owner)
    {
        this.owner = owner;
    }

    public GameObject Instance => instance;

    public void Spawn(GameObject prefab)
    {
        if (prefab == null)
        {
            Debug.LogError("[PlayerLifecycle] Player prefab not assigned.");
            return;
        }

        if (instance != null) Object.Destroy(instance);

        instance = Object.Instantiate(prefab);
        instance.name = "Player";
        Services.Get<IPlayerService>().Register(instance.GetComponent<Player>());

        AssignCameraTarget();
    }

    public void DestroyInstance()
    {
        if (instance == null) return;
        Object.Destroy(instance);
        instance = null;
        Services.Get<IPlayerService>().Unregister(owner.Player);
    }

    public void PlaceAtAnchor(string anchorID)
    {
        if (instance == null)
        {
            Debug.LogWarning("[PlayerLifecycle] No player instance to place at spawn anchor.");
            return;
        }

        IFastTravelService fastTravel;
        if (!Services.TryGet(out fastTravel))
        {
            Debug.LogError("[PlayerLifecycle] IFastTravelService missing — cannot resolve spawn anchor.");
            return;
        }

        Transform anchor = fastTravel.FindAnchorTransform(anchorID);
        if (anchor != null)
        {
            instance.transform.position = anchor.position;

            PlayerController controller = instance.GetComponent<PlayerController>();
            if (controller != null) controller.SnapToGround();

            owner.ResetBackgroundParallax();

            CameraFollow2D cam = Services.Get<ICameraService>().Current;
            cam?.SnapToTarget();
        }
        else
        {
            Debug.LogWarning($"[PlayerLifecycle] Spawn anchor '{anchorID}' not found.");
        }
    }

    public void LoadInventory(InventorySaveData inventoryData)
    {
        if (instance == null) return;

        if (owner.Player.Inventory == null)
        {
            Debug.LogError("[PlayerLifecycle] PlayerInventoryManager not found on player instance.");
            return;
        }

        owner.Player.Inventory.LoadFromSaveData(inventoryData);
    }

    public void ClearInventory()
    {
        if (instance == null) return;
        owner.Player.Inventory.LoadFromSaveData(new InventorySaveData());
    }

    public void LoadEquipment(SaveData data)
    {
        Player p = Services.Get<IPlayerService>().Current;
        if (p == null || p.Equipment == null) return;

        p.Equipment.LoadEquippedGearSaveData(data.equippedGear);

        if (data.equippedSecondaryGem != null && !string.IsNullOrEmpty(data.equippedSecondaryGem.InstTemplateID))
            p.Equipment.EquipSecondaryGem(data.equippedSecondaryGem);
        else
            p.Equipment.ClearSecondaryGem();

        if (data.equippedWeapon != null && !string.IsNullOrEmpty(data.equippedWeapon.InstTemplateID))
        {
            p.Equipment.EquipWeapon(data.equippedWeapon);
        }
        else
        {
            p.Equipment.ClearWeapon();
            if (p.Equipment.TryEquipStartingWeapon())
                Debug.LogWarning("[PlayerLifecycle] Save data had no equipped weapon - equipped the starting weapon as a fallback.");
            else
                Debug.LogError("[PlayerLifecycle] Save data had no equipped weapon and no starting-weapon fallback available; the player cannot attack.");
        }

        if (data.equippedPrimaryGemSaved)
            p.Equipment.EquipSpecialAttackByID(data.equippedPrimaryGemID);
        else
            p.Equipment.ClearSpecialAttack();
    }

    public void ClearEquipment()
    {
        Player p = Services.Get<IPlayerService>().Current;
        if (p == null || p.Equipment == null) return;

        p.Equipment.ClearAllGear();
        p.Equipment.ClearSecondaryGem();
        p.Equipment.ClearWeapon();
    }

    private void AssignCameraTarget()
    {
        CameraFollow2D cam = Services.Get<ICameraService>().Current;
        if (cam != null)
            cam.SetTarget(instance.transform);
        else
            Debug.LogWarning("[PlayerLifecycle] No CameraFollow2D found in scene to assign player target.");
    }
}