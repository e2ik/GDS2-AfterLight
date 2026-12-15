using System.Collections.Generic;
using Enemies;
using UnityEngine;

public static class RunStats
{
    public static float TimePlayed { get; private set; }
    public static int EnemiesDefeated { get; private set; }
    public static int Deaths { get; private set; }
    public static int EpicsFound { get; private set; }
    public static int LegendariesFound { get; private set; }

    private static readonly HashSet<EnemyHealth> countedDead = new HashSet<EnemyHealth>();
    private static bool _initialized;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _initialized = false;
        Reset();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (_initialized) return;
        if (!Services.TryGet(out EventBus bus)) return;
        _initialized = true;

        bus.Subscribe<EnemyDamaged>(HandleEnemyDamaged);
        bus.Subscribe<RespawnStarted>(HandleRespawnStarted);
        bus.Subscribe<ItemCollected>(HandleItemCollected);

        GameObject runner = new GameObject("RunStatsTimer");
        runner.hideFlags = HideFlags.HideInHierarchy;
        Object.DontDestroyOnLoad(runner);
        runner.AddComponent<RunStatsTimer>();
    }

    public static void Reset()
    {
        TimePlayed = 0f;
        EnemiesDefeated = 0;
        Deaths = 0;
        EpicsFound = 0;
        LegendariesFound = 0;
        countedDead.Clear();
    }

    public static RunStatsSaveData ToSaveData()
    {
        return new RunStatsSaveData
        {
            timePlayed = TimePlayed,
            enemiesDefeated = EnemiesDefeated,
            deaths = Deaths,
            epicsFound = EpicsFound,
            legendariesFound = LegendariesFound
        };
    }

    public static void Restore(RunStatsSaveData data)
    {
        Reset();
        if (data == null) return;

        TimePlayed = Mathf.Max(0f, data.timePlayed);
        EnemiesDefeated = Mathf.Max(0, data.enemiesDefeated);
        Deaths = Mathf.Max(0, data.deaths);
        EpicsFound = Mathf.Max(0, data.epicsFound);
        LegendariesFound = Mathf.Max(0, data.legendariesFound);
    }

    public static string FormatTime(float seconds)
    {
        int total = Mathf.FloorToInt(seconds);
        int hours = total / 3600;
        int minutes = (total / 60) % 60;
        int secs = total % 60;
        return hours > 0 ? $"{hours}:{minutes:00}:{secs:00}" : $"{minutes}:{secs:00}";
    }

    internal static void AddTime(float seconds) => TimePlayed += seconds;

    private static void HandleEnemyDamaged(EnemyDamaged evt)
    {
        EnemyHealth health = evt.Health;
        if (health == null) return;

        if (health.CurrentHealth > 0)
        {
            countedDead.Remove(health);
            return;
        }

        if (countedDead.Add(health)) EnemiesDefeated++;
    }

    private static void HandleRespawnStarted(RespawnStarted evt) => Deaths++;

    private static void HandleItemCollected(ItemCollected evt)
    {
        ERarity? rarity = evt.Rarity;
        if (!rarity.HasValue) return;
        if (rarity.Value == ERarity.Epic) EpicsFound++;
        else if (rarity.Value == ERarity.Legendary) LegendariesFound++;
    }

    private class RunStatsTimer : MonoBehaviour
    {
        private IGameStateService gameState;

        private void Update()
        {
            if (gameState == null && !Services.TryGet(out gameState)) return;

            if (gameState.CurrentState == GameManager.GameState.Game && Time.timeScale > 0f) AddTime(Time.unscaledDeltaTime);
        }
    }
}
