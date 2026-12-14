public interface IGameFlowService
{
    void ReturnToTitle();
    void LoadGame();
    void NewGame();
    void LoadCredits();
    void PlayEndCredits(bool standardCredits = false);
    void ForceReloadAndRespawn(FastTravelNodeSO node, AreaSide side, System.Action onComplete);
    void ForceReloadAndRespawnAtStart(System.Action onComplete);
    void ResetBackgroundParallax();
}