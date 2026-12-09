public interface IGameFlowService
{
    void ReturnToTitle();
    void LoadGame();
    void NewGame();
    void LoadCredits();
    void PlayEndCredits();
    void ForceReloadAndRespawn(FastTravelNodeSO node, AreaSide side, System.Action onComplete);
    void ForceReloadAndRespawnAtStart(System.Action onComplete);
    void ResetBackgroundParallax();
}