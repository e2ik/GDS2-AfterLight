using System;
using System.Collections.Specialized;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using Tutorial;

public class SaveManager : MonoBehaviour, ISaveService
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void SyncSaveFilesToIndexedDB();
#endif
    
    public bool IsSandBox { get; private set; }

    public bool HasSaveFile => File.Exists(SavePath);
    private string SavePath => Path.Combine(Application.persistentDataPath, "save.json");
    private string TempSavePath => Path.Combine(Application.persistentDataPath, "save.tmp");

    [SerializeField] private WorldMapStateSO worldMapState;
    private SaveData _currentSaveData;
    public SaveData GetSaveData() => _currentSaveData;

    public bool IsAvailable => true;

    private void OnDestroy()
    {
        if (Services.TryGet(out ISaveService current) && ReferenceEquals(current, this))
            Services.Register<ISaveService>(NullSaveService.Instance);
    }

    private void Awake()
    {
        if (Services.TryGet(out ISaveService existing) && existing is SaveManager other && other != null && other != this) { Destroy(gameObject); return; }
        Services.Register<ISaveService>(this);
        DontDestroyOnLoad(gameObject);

        if (HasSaveFile)
        {
            LoadGame();
        }
        else
        {
            InitializeNewSaveData();
        }
    }

    public void CreateNewSaveData()
    {
        RunStats.Reset();
        InitializeNewSaveData();
        CommitToDisk();
    }

    private void InitializeNewSaveData()
    {
        _currentSaveData = new SaveData
        {
            progress = new ProgressSaveData(),
            chestData = new ChestSaveData(),
            inventoryData = new InventorySaveData(),
            runStats = new RunStatsSaveData()
        };
    }

    private void WriteEquipmentToSaveData(PlayerEquipmentManager equipment)
    {
        _currentSaveData.equippedGear = equipment.GetEquippedGearSaveData();
        _currentSaveData.equippedSecondaryGem = equipment.SecondaryGem;
        _currentSaveData.equippedWeapon = equipment.EquippedWeapon;
        _currentSaveData.equippedPrimaryGemID = equipment.GetEquippedPrimaryGemID();
        _currentSaveData.equippedPrimaryGemSaved = true;
    }

    public void CommitToDisk()
    {
        if (_currentSaveData == null || IsSandBox) return;

        Player player = Services.Get<IPlayerService>().Current;
        if (player != null && player.Equipment != null)
        {
            WriteEquipmentToSaveData(player.Equipment);
        }

        if (TutorialDirector.Instance != null)
            _currentSaveData.progress.completedTutorialSequenceIDs = TutorialDirector.Instance.GetCompletedSequencesForSave();

        _currentSaveData.runStats = RunStats.ToSaveData();

        try
        {
            string json = JsonUtility.ToJson(_currentSaveData, prettyPrint: true);

            File.WriteAllText(TempSavePath, json);
            File.Copy(TempSavePath, SavePath, overwrite: true);
            File.Delete(TempSavePath);

#if UNITY_WEBGL && !UNITY_EDITOR
            SyncSaveFilesToIndexedDB();
#endif

            Debug.Log($"Saved successfully to {SavePath}");
        }
        catch (Exception e)
        {
            Debug.LogError($"[SaveManager] Failed to write save file: {e.Message}");
        }
    }

    public SaveData LoadGame()
    {
        if (!HasSaveFile)
        {
            Debug.LogWarning("No save file found. Initializing default data.");
            InitializeNewSaveData();
            return _currentSaveData;
        }

        try
        {
            string json = File.ReadAllText(SavePath);
            _currentSaveData = JsonUtility.FromJson<SaveData>(json);
        }
        catch (Exception e)
        {
            Debug.LogError($"[SaveManager] Failed to load save file: {e.Message}");
            _currentSaveData = new SaveData();
        }

        EnsureDataIntegrity();
        RunStats.Restore(_currentSaveData.runStats);
        return _currentSaveData;
    }

    private void EnsureDataIntegrity()
    {
        if (_currentSaveData == null) _currentSaveData = new SaveData();
        if (_currentSaveData.progress == null) _currentSaveData.progress = new ProgressSaveData();
        if (_currentSaveData.chestData == null) _currentSaveData.chestData = new ChestSaveData();
        if (_currentSaveData.chestData.openedChestIDs == null)
            _currentSaveData.chestData.openedChestIDs = new System.Collections.Generic.List<string>();
        if (_currentSaveData.inventoryData == null) _currentSaveData.inventoryData = new InventorySaveData();
        if (_currentSaveData.equippedGear == null)
            _currentSaveData.equippedGear = new System.Collections.Generic.List<EquippedGearSaveData>();
        if (_currentSaveData.progress.completedTutorialSequenceIDs == null)
            _currentSaveData.progress.completedTutorialSequenceIDs = new System.Collections.Generic.List<string>();
        if (_currentSaveData.progress.storyFlags == null)
            _currentSaveData.progress.storyFlags = new System.Collections.Generic.List<string>();
    }

    public void SaveProgressAtLocation(string sceneName, string anchorID, AreaSide side)
    {
        _currentSaveData.progress.lastVisitedSceneName = sceneName;
        _currentSaveData.progress.lastSpawnAnchorID = anchorID;
        _currentSaveData.progress.lastAreaSide = side;

        if (worldMapState != null)
        {
            _currentSaveData.progress.unlockedFastTravelIDs = worldMapState.ToSaveIDs();
        }

        Player player = Services.Get<IPlayerService>().Current;
        if (player != null)
        {
            if (player.Inventory != null)
                _currentSaveData.inventoryData = player.Inventory.ToSaveData();

            if (player.Equipment != null)
            {
                // Debug.Log($"[SaveDebug] Player={player.GetInstanceID()} EquippedWeapon={(player.Equipment.EquippedWeapon != null ? player.Equipment.EquippedWeapon.InstTemplateID : "NULL")}");

                WriteEquipmentToSaveData(player.Equipment);
            }
        }

        CommitToDisk();
    }

    public void SaveProgressAtLocation(string sceneName, string anchorID)
    {
        AreaSide currentSide = Services.TryGet(out IGameStateService gameState) ? gameState.CurrentAreaSide : AreaSide.Exterior;
        SaveProgressAtLocation(sceneName, anchorID, currentSide);
    }

    public bool IsChestOpened(string chestID)
    {
        if (_currentSaveData?.chestData?.openedChestIDs == null) return false;
        return _currentSaveData.chestData.openedChestIDs.Contains(chestID);
    }

    public void MarkChestOpened(string chestID)
    {
        if (_currentSaveData?.chestData?.openedChestIDs == null) return;

        if (!_currentSaveData.chestData.openedChestIDs.Contains(chestID))
        {
            _currentSaveData.chestData.openedChestIDs.Add(chestID);
        }
    }

    public bool HasStoryFlag(string flag)
    {
        if (_currentSaveData?.progress?.storyFlags == null) return false;
        return _currentSaveData.progress.storyFlags.Contains(flag);
    }

    public void SetStoryFlag(string flag)
    {
        if (_currentSaveData?.progress?.storyFlags == null) return;

        if (!_currentSaveData.progress.storyFlags.Contains(flag))
        {
            _currentSaveData.progress.storyFlags.Add(flag);
        }
    }

    public InventorySaveData GetInventorySaveData()
    {
        return _currentSaveData?.inventoryData;
    }

    public void SaveInventory(InventorySaveData data)
    {
        _currentSaveData.inventoryData = data;
    }

    private void OnApplicationQuit()
    {
        CommitToDisk();
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus)
        {
            CommitToDisk();
        }
    }

    public void BeginSandBox()
    {
        IsSandBox = true;
        RunStats.Reset();
        InitializeNewSaveData();
    }

    public void EndSandBox()
    {
        if (!IsSandBox)
            return;

        IsSandBox = false;

        if (HasSaveFile)
            LoadGame();
        else
        {
            RunStats.Reset();
            InitializeNewSaveData();
        }
    }
}