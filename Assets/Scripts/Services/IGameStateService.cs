public interface IGameStateService
{
    GameManager.GameState CurrentState { get; }
    AreaSide CurrentAreaSide { get; }

    void SetAreaSide(AreaSide side);
    void ApplyAreaSide(AreaSide side);
    event System.Action<AreaSide> OnAreaSideChanged;
    event System.Action<GameManager.GameState> OnStateChanged;

    bool CreditsFromTitle { get; }
    bool CreditsOpen { get; }
}