using System.Collections;
using System.Collections.Generic;
using Enemies.Cutscene;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Tutorial;
using Enemies;

public class GameManager : MonoBehaviour, IGameStateService, IGameConfigService, IGameFlowService
{
    public static GameManager Instance { get; private set; }

    public enum GameState
    {
        Title,
        Game,
    }

    [Header("State Debug")]
    [SerializeField] private GameState currentState = GameState.Title;
    public GameState CurrentState => currentState;

    [Header("Area State")]
    [SerializeField] private AreaSide currentAreaSide = AreaSide.Exterior;
    public AreaSide CurrentAreaSide => currentAreaSide;
    [SerializeField] private CanvasGroup fadeCanvas;
    public CanvasGroup FadeCanvas => fadeCanvas;

    public event System.Action<AreaSide> OnAreaSideChanged;

    [Header("Scene Names")]
    [SerializeField] private string masterSceneName = "WorldMaster";
    [SerializeField] private string defaultStartSceneName = "StartingArea";
    [SerializeField] private string defaultSpawnAnchorID = "DefaultSpawn";
    [SerializeField] private AreaSide defaultStartAreaSide = AreaSide.Interior;
    [SerializeField] private string titleSceneName = "TitleScene";
    [SerializeField] private string creditsSceneName = "Credits";
    [SerializeField, Min(0f)] private float creditsFadeDuration = 1f;
    [SerializeField, Min(0f)] private float returnToTitleFadeDuration = 0.75f;

    [Header("Dynamic Music")]
    [SerializeField] private bool unlockDynamicMusicOnLoad = true;
    [SerializeField] private string[] keepMusicLockedAnchors = { "HospitalPark" };
    [SerializeField] private string[] keepMusicLockedNodeIDs = { "T01" };

    [Header("Player")]
    [SerializeField] private GameObject playerPrefab;

    [Header("References")]
    [SerializeField] private WorldMapStateSO worldMapState;
    [SerializeField] private float startupFadeDuration = 0.5f;
    [SerializeField] private float respawnFadeDuration = 0.5f;

    [Header("Cutscenes")] [SerializeField] private string introCutsceneFile = "IntroCutscene.mp4";
    
    [Header("Item Colors")]
    [SerializeField] private Color commonColor = new Color(0.69f, 0.69f, 0.69f);
    [SerializeField] private Color rareColor = new Color(0.56f, 0.76f, 1.0f);
    [SerializeField] private Color epicColor = new Color(0.78f, 0.61f, 1.0f);
    [SerializeField] private Color legendaryColor = new Color(1.0f, 0.71f, 0.44f);
    [SerializeField] private Color defaultRarityColor = Color.white;
    [SerializeField] private Color keyItemColor = Color.yellow;
    [SerializeField] private Color loreItemColor = Color.cyan;

    [Header("Attack Force Colors")]
    [SerializeField, ColorUsage(false, true)] private Color zeroForceColor = Color.white;
    [SerializeField, ColorUsage(false, true)] private Color lightForceColor = Color.cyan;
    [SerializeField, ColorUsage(false, true)] private Color mediumForceColor = Color.yellow;
    [SerializeField, ColorUsage(false, true)] private Color heavyForceColor = Color.red;

    [Header("Loot Rarity Odds")]
    [SerializeField] private RarityWeights defaultRarityOdds = new RarityWeights();
    public RarityWeights DefaultRarityOdds => defaultRarityOdds;

    private PlayerLifecycle playerLifecycle;
    private SceneFlowController sceneFlow;
    public Player Player => Services.Get<IPlayerService>().Current;

    [Header("Dev Tools")]
    [SerializeField] private InputActionReference unlockAllFastTravelAction;
    [SerializeField] private bool disableTutorials = false;
    [SerializeField] private bool skipCutscenes = false;
    [SerializeField] private bool oneHitKillEnemies = false;
    [SerializeField] private bool spawnAllLegendaries = false;
    [SerializeField] private bool skillMeterAlwaysFull = false;
    [SerializeField] private bool godMode = false;
    [SerializeField] private bool preventPlayerDeath = false;

    public bool TutorialsDisabled => disableTutorials || BossRushManager.IsActive;
    public bool OneHitKillEnemies => oneHitKillEnemies;
    public bool SkillMeterAlwaysFull => skillMeterAlwaysFull;
    public bool GodMode => godMode;
    public bool PreventPlayerDeath => preventPlayerDeath;

    [Header("Enemy Attack Cap")]
    [SerializeField, Min(0)] private int maxConcurrentAttackers = 2;
    [SerializeField, Min(0f)] private float attackSlotCooldown = 0.3f;
    [SerializeField, Range(0f, 1f)] private float extraAttackerChance = 0.25f;
    [SerializeField, Min(0)] private int maxExtraAttackers = 1;
    [SerializeField, Min(0.1f)] private float extraAttackerRollInterval = 1f;

    public int MaxConcurrentAttackers => maxConcurrentAttackers;
    public float AttackSlotCooldown => attackSlotCooldown;
    public float ExtraAttackerChance => extraAttackerChance;
    public int MaxExtraAttackers => maxExtraAttackers;
    public float ExtraAttackerRollInterval => extraAttackerRollInterval;

    [Header("Parry")]
    [SerializeField] private bool projectilesIgnoreParryDirection = false;

    public bool ProjectilesIgnoreParryDirection => projectilesIgnoreParryDirection;

    // Config the scene-flow controller reads while orchestrating loads/respawns.
    internal string MasterSceneName => masterSceneName;
    internal string DefaultStartSceneName => defaultStartSceneName;
    internal string DefaultSpawnAnchorID => defaultSpawnAnchorID;
    internal AreaSide DefaultStartAreaSide => defaultStartAreaSide;
    internal string TitleSceneName => titleSceneName;
    internal string CreditsSceneName => creditsSceneName;
    internal float CreditsFadeDuration => creditsFadeDuration;
    internal float ReturnToTitleFadeDuration => returnToTitleFadeDuration;
    internal float StartupFadeDuration => startupFadeDuration;
    internal float RespawnFadeDuration => respawnFadeDuration;
    internal string IntroCutsceneFile => introCutsceneFile;
    internal bool SkipCutscenes => skipCutscenes;
    internal bool UnlockDynamicMusicOnLoad => unlockDynamicMusicOnLoad;
    internal string[] KeepMusicLockedAnchors => keepMusicLockedAnchors;
    internal string[] KeepMusicLockedNodeIDs => keepMusicLockedNodeIDs;
    internal WorldMapStateSO WorldMapState => worldMapState;
    internal bool ReturningToTitle { get => returningToTitle; set => returningToTitle = value; }
    internal void SetStatePublic(GameState s) => SetState(s);
    internal void UpdateHudVisibilityPublic() => UpdateHudVisibility();
    internal void SpawnPlayerPublic() => SpawnPlayer();
    internal void PlacePlayerAtAnchorPublic(string id) => PlacePlayerAtAnchor(id);
    internal void LoadPlayerInventoryPublic(InventorySaveData d) => LoadPlayerInventory(d);
    internal void ClearPlayerInventoryPublic() => ClearPlayerInventory();
    internal void LoadPlayerEquipmentPublic(SaveData d) => LoadPlayerEquipment(d);
    internal void ClearPlayerEquipmentPublic() => ClearPlayerEquipment();
    internal ISaveService Save => GetSaveManager();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        playerLifecycle = new PlayerLifecycle(this);
        sceneFlow = new SceneFlowController(this);
        Services.Register<IGameStateService>(this);
        Services.Register<IGameConfigService>(this);
        Services.Register<IGameFlowService>(this);
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += HandleSceneLoaded;

        if (unlockAllFastTravelAction != null)
        {
            unlockAllFastTravelAction.action.Enable();
            unlockAllFastTravelAction.action.performed += ctx => UnlockAllFastTravelNodes();
        }

        SpawnBackground();
    }

    private ISaveService GetSaveManager()
    {
        return Services.Get<ISaveService>();
    }


    #region Area State

    public void SetAreaSide(AreaSide side)
    {
        if (currentAreaSide == side) return;
        currentAreaSide = side;
        OnAreaSideChanged?.Invoke(side);
    }

    public void ApplyAreaSide(AreaSide side)
    {
        SceneAreaState[] areaStates = FindObjectsByType<SceneAreaState>(FindObjectsSortMode.None);
        if (areaStates.Length == 0)
        {
            SetAreaSide(side);
            return;
        }

        foreach (var areaState in areaStates)
        {
            areaState.SetSide(side);
        }
    }

    public void ResetBackgroundParallax()
    {
        if (background != null) background.ResetParallax();
    }

    #endregion

    #region Dev Tools

    private void Update()
    {
        if (spawnAllLegendaries && Services.Get<IInventoryService>().Inventory != null)
        {
            spawnAllLegendaries = false;
            SpawnAllLegendaries();
        }
    }

    public void SpawnAllLegendaries() => SpawnAllOfRarity(ERarity.Legendary);
    
    public void SpawnAllOfRarity(ERarity rarity)
    {
        PlayerInventoryManager inventory = Services.Get<IInventoryService>().Inventory;
        if (inventory == null) return;

        int count = 0;

        if (GameDatabase.WeaponTemplateDB != null && GameDatabase.WeaponTemplateDB.weaponTemplates != null)
        {
            foreach (var def in GameDatabase.WeaponTemplateDB.weaponTemplates)
            {
                if (def == null) continue;
                inventory.AddItemToInventory(def.CreateInstance(rarity));
                count++;
            }
        }

        if (GameDatabase.GearTemplateDB != null && GameDatabase.GearTemplateDB.gearTemplates != null)
        {
            foreach (var def in GameDatabase.GearTemplateDB.gearTemplates)
            {
                if (def == null) continue;
                inventory.AddItemToInventory(def.CreateInstance(rarity));
                count++;
            }
        }

        if (GameDatabase.SecondaryGemTemplateDB != null && GameDatabase.SecondaryGemTemplateDB.secondaryGemTemplates != null)
        {
            foreach (var def in GameDatabase.SecondaryGemTemplateDB.secondaryGemTemplates)
            {
                if (def == null) continue;
                inventory.AddItemToInventory(def.CreateInstance(rarity));
                count++;
            }
        }

        Debug.Log($"[GameManager] Dev: added {count} {rarity} items to the inventory.");
    }

    public void UnlockAllSkills()
    {
        PlayerInventoryManager inventory = Services.Get<IInventoryService>().Inventory;
        if (inventory == null) return;
        
        if (GameDatabase.PrimaryGemTemplateDB != null && GameDatabase.PrimaryGemTemplateDB.primaryGemTemplates != null)
        {
            foreach (var def in GameDatabase.PrimaryGemTemplateDB.primaryGemTemplates)
            {
                if (def == null) continue;
                inventory.AddItemToInventory(def.CreateInstance());
            }
        }
    }

    public void UnlockAllFastTravelNodes()
    {
        if (worldMapState == null)
        {
            Debug.LogWarning("[GameManager] No WorldMapState assigned — can't unlock fast travel nodes.");
            return;
        }

        IReadOnlyList<FastTravelNodeSO> allNodes = FastTravelNodeResolver.GetAllNodes();
        if (allNodes == null || allNodes.Count == 0)
        {
            Debug.LogWarning("[GameManager] FastTravelNodeResolver returned no nodes to unlock.");
            return;
        }

        foreach (var node in allNodes)
        {
            worldMapState.UnlockNode(node);
        }

        Debug.Log($"[GameManager] Dev tool: unlocked all {allNodes.Count} fast travel nodes.");
    }

    #endregion

    #region State Machine Logic

    private void SetState(GameState newState)
    {
        if (currentState == newState)
        {
            UpdateHudVisibility();
            return;
        }

        currentState = newState;
        UpdateHudVisibility();

        switch (currentState)
        {
            case GameState.Title:
                Time.timeScale = 1f;
                break;

            case GameState.Game:
                Time.timeScale = 1f;

                if (Player != null && Player.Controller != null)
                {
                    Player.Controller.FreezeMovement(false);
                }
                break;
        }
    }

    #endregion

    #region Flow Routines

    public void NewGame() => sceneFlow.NewGame();

    public void LoadGame() => sceneFlow.LoadGame();

    public bool CreditsOpen => sceneFlow.CreditsOpen;
    public bool CreditsFromTitle => sceneFlow.CreditsFromTitle;
    private bool returningToTitle;

    public void LoadCredits() => sceneFlow.LoadCredits();

    public void PlayEndCredits(bool standardCredits = false) => sceneFlow.PlayEndCredits(standardCredits);

    public void ReturnToTitle() => sceneFlow.ReturnToTitle();

    public void DestroyPlayer() => playerLifecycle.DestroyInstance();

    private void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            Services.Unregister<IGameStateService>();
            Services.Unregister<IGameConfigService>();
            Services.Unregister<IGameFlowService>();
        }
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != masterSceneName) return;

        UpdateHudVisibility();
        if (currentState != GameState.Game) Services.Get<IFadeService>().FadeTo(1f, 0f);
    }

    private void UpdateHudVisibility()
    {
        GameUI.PlayerHUD hud = FindFirstObjectByType<GameUI.PlayerHUD>(FindObjectsInactive.Include);
        if (hud == null) return;

        CanvasGroup group = hud.GetComponent<CanvasGroup>();
        if (group == null) group = hud.gameObject.AddComponent<CanvasGroup>();

        bool visible = currentState == GameState.Game;
        group.alpha = visible ? 1f : 0f;
        group.blocksRaycasts = visible;
        group.interactable = visible;
    }

    #endregion

    #region Respawn (Death Flow)

    public void ForceReloadAndRespawn(FastTravelNodeSO node, AreaSide side, System.Action onComplete) => sceneFlow.ForceReloadAndRespawn(node, side, onComplete);

    public void ForceReloadAndRespawnAtStart(System.Action onComplete) => sceneFlow.ForceReloadAndRespawnAtStart(onComplete);

    #endregion

    #region Scene & Player Management

    private void SpawnPlayer() => playerLifecycle.Spawn(playerPrefab);

    private void PlacePlayerAtAnchor(string anchorID) => playerLifecycle.PlaceAtAnchor(anchorID);

    #endregion

    #region Inventory & Equipment Data Handling

    private void LoadPlayerInventory(InventorySaveData inventoryData) => playerLifecycle.LoadInventory(inventoryData);

    private void ClearPlayerInventory() => playerLifecycle.ClearInventory();

    private void LoadPlayerEquipment(SaveData data) => playerLifecycle.LoadEquipment(data);

    private void ClearPlayerEquipment() => playerLifecycle.ClearEquipment();

    #endregion

    public Color GetRarityColor(ERarity rarity)
    {
        switch (rarity)
        {
            case ERarity.Common: return commonColor;
            case ERarity.Rare: return rareColor;
            case ERarity.Epic: return epicColor;
            case ERarity.Legendary: return legendaryColor;
            default: return defaultRarityColor;
        }
    }

    public Color GetAttackForceColor(AttackForce force)
    {
        switch (force)
        {
            case AttackForce.Light: return lightForceColor;
            case AttackForce.Medium: return mediumForceColor;
            case AttackForce.Heavy: return heavyForceColor;
            default: return zeroForceColor;
        }
    }

    public Color KeyItemColor => keyItemColor;
    public Color LoreItemColor => loreItemColor;

    [Header("Background")]
    [SerializeField] private ParallaxBackground backgroundPrefab;
    private ParallaxBackground background;
    public ParallaxBackground Background => background;

    #region Background

    private void SpawnBackground()
    {
        if (backgroundPrefab == null) return;

        background = Instantiate(backgroundPrefab, transform);
        background.name = "Background";
    }

    #endregion

    public void StartBossRush() => sceneFlow.StartBossRush();
}