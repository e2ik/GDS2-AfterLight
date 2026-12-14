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

    private GameObject _playerInstance;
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

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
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
        if (spawnAllLegendaries && Player != null && Player.Inventory != null)
        {
            spawnAllLegendaries = false;
            SpawnAllLegendaries();
        }
    }

    public void SpawnAllLegendaries() => SpawnAllOfRarity(ERarity.Legendary);
    
    public void SpawnAllOfRarity(ERarity rarity)
    {
        if (Player == null || Player.Inventory == null) return;

        PlayerInventoryManager inventory = Player.Inventory;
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
        if (Player == null || Player.Inventory == null) return;

        PlayerInventoryManager inventory = Player.Inventory;
        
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

    public void NewGame()
    {
        PrefabSpawner.ClearDefeated();
        StartCoroutine(NewGameRoutine());
    }

    public void LoadGame()
    {
        PrefabSpawner.ClearDefeated();
        StartCoroutine(LoadGameRoutine());
    }

    public bool CreditsOpen { get; private set; }
    public bool CreditsFromTitle { get; private set; }
    private bool returningToTitle;

    public void LoadCredits()
    {
        if (CreditsOpen || string.IsNullOrEmpty(creditsSceneName)) return;
        StartCoroutine(LoadCreditsRoutine());
    }

    private IEnumerator LoadCreditsRoutine()
    {
        CreditsOpen = true;
        CreditsFromTitle = CurrentState == GameState.Title;

        EventSystem eventSystem = EventSystem.current;
        GameObject previousSelection = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
        if (eventSystem != null) eventSystem.enabled = false;

        if (Services.Get<IFadeService>().IsAvailable)
            yield return Services.Get<IFadeService>().FadeOut(creditsFadeDuration);

        List<CanvasGroup> hiddenGroups = new List<CanvasGroup>();
        List<float> hiddenAlphas = new List<float>();
        HideSceneCanvases(SceneManager.GetActiveScene(), hiddenGroups, hiddenAlphas);

        AsyncOperation load = SceneManager.LoadSceneAsync(creditsSceneName, LoadSceneMode.Additive);
        while (load != null && !load.isDone) yield return null;

        while (SceneManager.GetSceneByName(creditsSceneName).isLoaded) yield return null;

        for (int i = 0; i < hiddenGroups.Count; i++)
            if (hiddenGroups[i] != null) hiddenGroups[i].alpha = hiddenAlphas[i];

        if (!returningToTitle && Services.Get<IFadeService>().IsAvailable)
            yield return Services.Get<IFadeService>().FadeIn(creditsFadeDuration);

        if (eventSystem != null)
        {
            eventSystem.enabled = true;
            if (previousSelection != null && previousSelection.activeInHierarchy) eventSystem.SetSelectedGameObject(previousSelection);
        }

        CreditsOpen = false;
        CreditsFromTitle = false;
    }

    private static void HideSceneCanvases(Scene scene, List<CanvasGroup> groups, List<float> alphas)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Canvas canvas in root.GetComponentsInChildren<Canvas>(true))
            {
                if (!canvas.isRootCanvas) continue;

                CanvasGroup group = canvas.GetComponent<CanvasGroup>();
                if (group == null) group = canvas.gameObject.AddComponent<CanvasGroup>();

                groups.Add(group);
                alphas.Add(group.alpha);
                group.alpha = 0f;
            }
        }
    }

    public void PlayEndCredits(bool standardCredits = false)
    {
        if (CreditsOpen || string.IsNullOrEmpty(creditsSceneName)) return;
        StartCoroutine(EndCreditsRoutine(standardCredits));
    }

    private IEnumerator EndCreditsRoutine(bool standardCredits)
    {
        CreditsOpen = true;
        CreditsFromTitle = standardCredits;
        Services.Get<ISaveService>().CommitToDisk();

        if (Services.Get<IFadeService>().IsAvailable)
            yield return Services.Get<IFadeService>().FadeOut(creditsFadeDuration);

        SetState(GameState.Title);

        if (_playerInstance != null)
        {
            Destroy(_playerInstance);
            _playerInstance = null;
            Services.Get<IPlayerService>().Unregister(Player);
        }

        AsyncOperation load = SceneManager.LoadSceneAsync(creditsSceneName, LoadSceneMode.Single);
        while (load != null && !load.isDone) yield return null;
    }

    public void ReturnToTitle()
    {
        BossRushManager.Instance?.Abort();
        FastTravelManager.Instance?.CancelTravel();
        StartCoroutine(ReturnToTitleRoutine());
    }

    private IEnumerator NewGameRoutine()
    {
        yield return LoadMasterSceneSingle();
        UpdateHudVisibility();

        Services.Get<IFadeService>().FadeTo(1f, 0f);

        if (WillPlayIntroCutscene()) CutscenePlayer.Instance.SetCutsceneUIHidden(true);

        if (Services.TryGet(out IWorldStreamService streamer)) yield return streamer.PreloadScenes();

        yield return PlayIntroCutscene();
        
        SpawnPlayer();

        TutorialDirector.Instance?.AbortActiveSequence();
        TutorialDirector.Instance?.ClearCompletedSequences();
        LootDropHistory.Clear();

        ClearPlayerInventory();
        ClearPlayerEquipment();

        Player.Equipment.RegisterInspectorAssignedStartingGear();

        ISaveService targetSaveManager = GetSaveManager();
        targetSaveManager.CreateNewSaveData();

        if (worldMapState != null)
        {
            worldMapState.ResetState();
        }

        if (Services.TryGet(out IFastTravelService fastTravel)) fastTravel.ClearLastVisitedNode();

        CameraRevealTrigger.ClearSessionTriggers();

        yield return LoadSceneAdditive(defaultStartSceneName);
        yield return null;

        SetAreaSide(defaultStartAreaSide);
        ApplyAreaSide(defaultStartAreaSide);

        PlacePlayerAtAnchor(defaultSpawnAnchorID);

        targetSaveManager.SaveProgressAtLocation(defaultStartSceneName, defaultSpawnAnchorID, defaultStartAreaSide);

        SetState(GameState.Game);

        if (CutscenePlayer.Instance != null) CutscenePlayer.Instance.SetCutsceneUIHidden(false);

        yield return Services.Get<IFadeService>().FadeIn(startupFadeDuration);
    }

    private IEnumerator LoadGameRoutine()
    {
        yield return LoadMasterSceneSingle();
        UpdateHudVisibility();

        Services.Get<IFadeService>().FadeTo(1f, 0f);

        if (Services.TryGet(out IWorldStreamService streamer)) yield return streamer.PreloadScenes();

        SpawnPlayer();

        if (Services.TryGet(out IFastTravelService fastTravel)) fastTravel.ClearLastVisitedNode();

        TutorialDirector.Instance?.AbortActiveSequence();

        SaveData data = GetSaveManager().LoadGame();

        if (data == null)
        {
            Debug.LogWarning("[GameManager] No save data found — falling back to new game.");
            TutorialDirector.Instance?.ClearCompletedSequences();
            ClearPlayerInventory();
            ClearPlayerEquipment();
            Player.Equipment.RegisterInspectorAssignedStartingGear();
            Services.Get<IMusicService>().SetAreaMusicForScene(defaultStartSceneName);
            
            yield return LoadSceneAdditive(defaultStartSceneName);
            yield return null;

            SetAreaSide(defaultStartAreaSide);
            ApplyAreaSide(defaultStartAreaSide);

            if (worldMapState != null) worldMapState.ResetState();
            PlacePlayerAtAnchor(defaultSpawnAnchorID);

            SetState(GameState.Game);

            yield return Services.Get<IFadeService>().FadeIn(startupFadeDuration);
            yield break;
        }

        LoadPlayerInventory(data.inventoryData);
        LoadPlayerEquipment(data);
        TutorialDirector.Instance?.LoadCompletedSequences(data.progress?.completedTutorialSequenceIDs);

        bool hasSavedLocation = data.progress != null
            && !string.IsNullOrEmpty(data.progress.lastVisitedSceneName)
            && !string.IsNullOrEmpty(data.progress.lastSpawnAnchorID);

        string sceneToLoad = hasSavedLocation ? data.progress.lastVisitedSceneName : defaultStartSceneName;
        string anchorToUse = hasSavedLocation ? data.progress.lastSpawnAnchorID : defaultSpawnAnchorID;

        Services.Get<IMusicService>().SetAreaMusicForScene(sceneToLoad);
        yield return LoadSceneAdditive(sceneToLoad);
        yield return null;

        AreaSide savedSide = hasSavedLocation ? data.progress.lastAreaSide : defaultStartAreaSide;
        SetAreaSide(savedSide);
        ApplyAreaSide(savedSide);

        if (data.progress != null && !string.IsNullOrEmpty(data.progress.lastInteractedFastTravelID))
        {
            FastTravelNodeSO lastNode = FastTravelNodeResolver.GetByID(data.progress.lastInteractedFastTravelID);
            if (lastNode != null)
            {
                if (Services.TryGet(out IFastTravelService travel)) travel.SetLastInteractedNode(lastNode);
            }
            else
            {
                Debug.LogWarning($"[GameManager] Could not resolve saved fast travel node ID '{data.progress.lastInteractedFastTravelID}'.");
            }
        }

        if (worldMapState != null && data.progress != null && data.progress.unlockedFastTravelIDs != null)
        {
            worldMapState.LoadFromSaveIDs(data.progress.unlockedFastTravelIDs);
        }
        else if (worldMapState != null)
        {
            worldMapState.ResetState();
        }

        PlacePlayerAtAnchor(anchorToUse);
        SetState(GameState.Game);

        if (unlockDynamicMusicOnLoad && hasSavedLocation && !KeepsMusicLocked(anchorToUse))
            MusicIntensityDriver.UnlockIntensity();

        yield return Services.Get<IFadeService>().FadeIn(startupFadeDuration);
    }

    private bool KeepsMusicLocked(string anchorID)
    {
        if (string.IsNullOrEmpty(anchorID)) return true;

        if (keepMusicLockedAnchors != null && System.Array.IndexOf(keepMusicLockedAnchors, anchorID) >= 0) return true;

        if (keepMusicLockedNodeIDs != null)
        {
            foreach (string nodeID in keepMusicLockedNodeIDs)
            {
                if (string.IsNullOrEmpty(nodeID)) continue;
                FastTravelNodeSO node = FastTravelNodeResolver.GetByID(nodeID);
                if (node != null && node.spawnAnchorID == anchorID) return true;
            }
        }

        return false;
    }

    private IEnumerator ReturnToTitleRoutine()
    {
        Services.Get<ISaveService>().CommitToDisk();
        returningToTitle = true;

        if (Services.Get<IFadeService>().IsAvailable)
            yield return Services.Get<IFadeService>().FadeOut(returnToTitleFadeDuration);

        SetState(GameState.Title);
        Services.Get<IMusicService>().PlayMenuMusic();

        if (_playerInstance != null)
        {
            Destroy(_playerInstance);
            _playerInstance = null;
            Services.Get<IPlayerService>().Unregister(Player);
        }
        
        if (Services.TryGet(out ISaveService endSaves)) endSaves.EndSandBox();

        AsyncOperation loadTitle = SceneManager.LoadSceneAsync(titleSceneName, LoadSceneMode.Single);
        while (!loadTitle.isDone)
        {
            yield return null;
        }

        returningToTitle = false;
        CreditsOpen = false;

        if (Services.Get<IFadeService>().IsAvailable)
            yield return Services.Get<IFadeService>().FadeIn(returnToTitleFadeDuration);
    }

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

    private bool WillPlayIntroCutscene()
    {
        return !skipCutscenes && !string.IsNullOrEmpty(introCutsceneFile) && CutscenePlayer.Instance != null;
    }

    private IEnumerator PlayIntroCutscene()
    {
        if (!WillPlayIntroCutscene())
        {
            Services.Get<IMusicService>().SetAreaMusicForScene(defaultStartSceneName);
            yield break;
        }

        IMusicService introMusic = Services.Get<IMusicService>();
        if (introMusic.IsAvailable)
        {
            introMusic.StopMusicForCutscene();
            introMusic.SetAreaMusicForScene(defaultStartSceneName);
            yield return new WaitForSecondsRealtime(introMusic.StopFadeDuration);
        }

        yield return CutscenePlayer.Instance.Play(introCutsceneFile);
        
        Services.Get<IMusicService>().RestartMusic();
    }

    #endregion

    #region Respawn (Death Flow)

    public void ForceReloadAndRespawn(FastTravelNodeSO node, AreaSide side, System.Action onComplete)
    {
        if (node == null)
        {
            Debug.LogWarning("[GameManager] ForceReloadAndRespawn called with a null node.");
            onComplete?.Invoke();
            return;
        }

        StartCoroutine(ForceReloadAndRespawnAtRoutine(node.targetSceneName, node.spawnAnchorID, side, onComplete));
    }

    public void ForceReloadAndRespawnAtStart(System.Action onComplete)
    {
        if(BossRushManager.IsActive)
        {
            BossRushManager.Instance.Fail();
            return;
        }
        
        StartCoroutine(ForceReloadAndRespawnAtRoutine(defaultStartSceneName, defaultSpawnAnchorID, defaultStartAreaSide, onComplete));
    }

    private IEnumerator ForceReloadAndRespawnAtRoutine(string targetScene, string anchorID, AreaSide side, System.Action onComplete)
    {
        if (Services.Get<IFadeService>().IsAvailable)
            yield return Services.Get<IFadeService>().FadeOut(respawnFadeDuration);

        Scene masterScene = SceneManager.GetSceneByName(masterSceneName);
        if (masterScene.isLoaded)
        {
            SceneManager.SetActiveScene(masterScene);
        }

        Scene existingTargetScene = SceneManager.GetSceneByName(targetScene);
        if (existingTargetScene.isLoaded)
        {
            AsyncOperation forcedUnload = SceneManager.UnloadSceneAsync(existingTargetScene);
            if (forcedUnload != null)
            {
                while (!forcedUnload.isDone)
                {
                    yield return null;
                }
            }
        }

        List<Scene> scenesToUnload = new List<Scene>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (scene.name != masterSceneName && scene.name != targetScene && scene.isLoaded)
            {
                scenesToUnload.Add(scene);
            }
        }

        foreach (Scene scene in scenesToUnload)
        {
            if (Services.TryGet(out IWorldStreamService streamer) && streamer.UsesResidentScenes)
            {
                streamer.MakeResident(scene);
                continue;
            }

            AsyncOperation asyncUnload = SceneManager.UnloadSceneAsync(scene);
            if (asyncUnload != null)
            {
                while (!asyncUnload.isDone)
                {
                    yield return null;
                }
            }
        }

        yield return LoadSceneAdditive(targetScene);
        yield return null;

        SetAreaSide(side);
        ApplyAreaSide(side);

        PlacePlayerAtAnchor(anchorID);

        Services.Get<ISaveService>().SaveProgressAtLocation(targetScene, anchorID, side);
        
        IMusicService music = Services.Get<IMusicService>();
        
        if(music != null && !music.SetAreaMusicForScene(targetScene))
            music.ExitBossMusicToPrevious();

        onComplete?.Invoke();

        if (Services.Get<IFadeService>().IsAvailable)
            yield return Services.Get<IFadeService>().FadeIn(respawnFadeDuration);
    }

    #endregion

    #region Scene & Player Management

    private IEnumerator LoadMasterSceneSingle()
    {
        AsyncOperation loadMaster = SceneManager.LoadSceneAsync(masterSceneName, LoadSceneMode.Single);
        while (!loadMaster.isDone)
        {
            yield return null;
        }

        Services.Get<IMusicService>().SetTargetIntensity(0.5f);
    }

    private IEnumerator LoadSceneAdditive(string sceneName)
    {
        if (Services.TryGet(out IWorldStreamService streamer) && streamer.ActivateResident(sceneName)) yield break;

        if (!SceneManager.GetSceneByName(sceneName).isLoaded)
        {
            AsyncOperation load = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            while (!load.isDone)
            {
                yield return null;
            }
        }
    }

    private void SpawnPlayer()
    {
        if (playerPrefab == null)
        {
            Debug.LogError("[GameManager] Player prefab not assigned.");
            return;
        }

        if (_playerInstance != null)
        {
            Destroy(_playerInstance);
        }

        _playerInstance = Instantiate(playerPrefab);
        _playerInstance.name = "Player";
        Services.Get<IPlayerService>().Register(_playerInstance.GetComponent<Player>());

        AssignCameraTarget();
    }

    private void AssignCameraTarget()
    {
        CameraFollow2D cam = Services.Get<ICameraService>().Current;
        if (cam != null)
        {
            cam.SetTarget(_playerInstance.transform);
        }
        else
        {
            Debug.LogWarning("[GameManager] No CameraFollow2D found in scene to assign player target.");
        }
    }

    private void PlacePlayerAtAnchor(string anchorID)
    {
        if (_playerInstance == null)
        {
            Debug.LogWarning("[GameManager] No player instance to place at spawn anchor.");
            return;
        }

        IFastTravelService fastTravel;
        if (!Services.TryGet(out fastTravel))
        {
            Debug.LogError("[GameManager] IFastTravelService missing — cannot resolve spawn anchor.");
            return;
        }

        Transform anchor = fastTravel.FindAnchorTransform(anchorID);
        if (anchor != null)
        {
            _playerInstance.transform.position = anchor.position;

            PlayerController controller = _playerInstance.GetComponent<PlayerController>();
            if (controller != null) controller.SnapToGround();

            ResetBackgroundParallax();

            CameraFollow2D cam = Services.Get<ICameraService>().Current;
            cam?.SnapToTarget();
        }
        else
        {
            Debug.LogWarning($"[GameManager] Spawn anchor '{anchorID}' not found.");
        }
    }

    #endregion

    #region Inventory & Equipment Data Handling

    private void LoadPlayerInventory(InventorySaveData inventoryData)
    {
        if (_playerInstance == null) return;

        if (Player.Inventory == null)
        {
            Debug.LogError("[GameManager] PlayerInventoryManager not found on player instance.");
            return;
        }

        Player.Inventory.LoadFromSaveData(inventoryData);
    }

    private void ClearPlayerInventory()
    {
        if (_playerInstance == null) return;
        Player.Inventory.LoadFromSaveData(new InventorySaveData());
    }

    private void LoadPlayerEquipment(SaveData data)
    {
        Player p = Services.Get<IPlayerService>().Current;
        if (p == null || p.Equipment == null) return;

        p.Equipment.LoadEquippedGearSaveData(data.equippedGear);

        if (data.equippedSecondaryGem != null && !string.IsNullOrEmpty(data.equippedSecondaryGem.InstTemplateID))
        {
            p.Equipment.EquipSecondaryGem(data.equippedSecondaryGem);
        }
        else
        {
            p.Equipment.ClearSecondaryGem();
        }

        if (data.equippedWeapon != null && !string.IsNullOrEmpty(data.equippedWeapon.InstTemplateID))
        {
            p.Equipment.EquipWeapon(data.equippedWeapon);
        }
        else
        {
            p.Equipment.ClearWeapon();
            if (p.Equipment.TryEquipStartingWeapon())
                Debug.LogWarning("[GameManager] Save data had no equipped weapon - equipped the starting weapon as a fallback.");
            else
                Debug.LogError("[GameManager] Save data had no equipped weapon and no starting-weapon fallback available; the player cannot attack.");
        }

        if (data.equippedPrimaryGemSaved)
        {
            p.Equipment.EquipSpecialAttackByID(data.equippedPrimaryGemID);
        }
        else
        {
            p.Equipment.ClearSpecialAttack();
        }
    }

    private void ClearPlayerEquipment()
    {
        Player p = Services.Get<IPlayerService>().Current;
        if (p == null || p.Equipment == null) return;

        p.Equipment.ClearAllGear();
        p.Equipment.ClearSecondaryGem();
        p.Equipment.ClearWeapon();
    }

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

    public void StartBossRush()
    {
        Debug.Log($"[BossRush] Start pressed. CreditsOpen={CreditsOpen}, IsActive={BossRushManager.IsActive}, Sandbox={Services.TryGet(out ISaveService sm) && sm.IsSandBox}");
        if (CreditsOpen)
            return;
        
        PrefabSpawner.ClearDefeated();
        StartCoroutine(BossRushRoutine());
    }

    private IEnumerator BossRushRoutine()
    {
        GetSaveManager()?.BeginSandBox();

        yield return LoadMasterSceneSingle();
        UpdateHudVisibility();
        Services.Get<IFadeService>().FadeTo(1f, 0f);

        BossRushManager rush = BossRushManager.Instance;
        Debug.Log($"[BossRush] Master loaded. Manager={(rush != null)}, IsActive={BossRushManager.IsActive}");

        if (rush == null)
        {
            Debug.LogError("[GameManager] No BossRushManager in the master scene");
            ReturnToTitle();
            yield break;
        }

        if (WorldStreamer.Instance != null)
            yield return WorldStreamer.Instance.PreloadScenes();
        
        SpawnPlayer();
        
        TutorialDirector.Instance?.AbortActiveSequence();
        LootDropHistory.Clear();
        ClearPlayerInventory();
        ClearPlayerEquipment();
        Player.Equipment.RegisterInspectorAssignedStartingGear();
        
        if(worldMapState != null)
            worldMapState.ResetState();
        
        FastTravelManager.Instance?.ClearLastVisitedNode();
        CameraRevealTrigger.ClearSessionTriggers();
        
        SetState(GameState.Game);
        rush.StartRush();
    }
}