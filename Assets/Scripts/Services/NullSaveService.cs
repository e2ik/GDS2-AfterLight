public sealed class NullSaveService : ISaveService
{
    public static readonly NullSaveService Instance = new NullSaveService();

    private NullSaveService() { }

    public bool IsAvailable => false;
    public bool HasSaveFile => false;
    public SaveData GetSaveData() => null;
    public void CreateNewSaveData() { }
    public SaveData LoadGame() => null;
    public void CommitToDisk() { }
    public void SaveProgressAtLocation(string sceneName, string anchorID, AreaSide side) { }
    public void SaveProgressAtLocation(string sceneName, string anchorID) { }
    public bool IsChestOpened(string chestID) => false;
    public void MarkChestOpened(string chestID) { }
    public bool HasStoryFlag(string flag) => false;
    public void SetStoryFlag(string flag) { }
    public InventorySaveData GetInventorySaveData() => null;
    public void SaveInventory(InventorySaveData data) { }
    public bool IsSandBox => false;
    public void BeginSandBox() { }
    public void EndSandBox() { }
}
