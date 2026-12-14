public interface ISaveService
{
    bool IsAvailable { get; }
    bool HasSaveFile { get; }
    SaveData GetSaveData();
    void CreateNewSaveData();
    SaveData LoadGame();
    void CommitToDisk();
    void SaveProgressAtLocation(string sceneName, string anchorID, AreaSide side);
    void SaveProgressAtLocation(string sceneName, string anchorID);
    bool IsChestOpened(string chestID);
    void MarkChestOpened(string chestID);
    bool HasStoryFlag(string flag);
    void SetStoryFlag(string flag);
    InventorySaveData GetInventorySaveData();
    void SaveInventory(InventorySaveData data);
    bool IsSandBox { get; }
    void BeginSandBox();
    void EndSandBox();
}
