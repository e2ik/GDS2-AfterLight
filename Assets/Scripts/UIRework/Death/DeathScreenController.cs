using UnityEngine;

public class DeathScreenController : MonoBehaviour
{
    public void OnRespawnClicked()
    {
        if (!Services.TryGet<IPlayerService>(out IPlayerService players) || players.Current == null)
        {
            Debug.LogWarning("[DeathScreenController] No player registered; cannot respawn.");
            return;
        }

        PlayerStats playerStats = players.Current.Stats;
        if (playerStats != null)
        {
            playerStats.OnRespawnButtonPressed();
        }
        else
        {
            Debug.LogWarning("[DeathScreenController] Player has no PlayerStats component; cannot respawn.");
        }
    }

    public void OnReturnToTitleClicked()
    {
        if (Services.TryGet(out IGameFlowService flow))
        {
            flow.ReturnToTitle();
        }
    }
}