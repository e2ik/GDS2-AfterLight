#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class SceneTestSetup
{
    private const string MarkerName = "SceneTestSetup";
    private const string RigMarkerName = "SceneTestRig";
    private const string MenuRoot = "Tools/GDS2/Scene Test Setup";
    private const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
    private const string ParallaxBgPrefabPath = "Assets/Prefabs/ParallaxBg.prefab";
    private const string HudPrefabPath = "Assets/Prefabs/UI/HUD.prefab";
    private const string DamageCanvasPrefabPath = "Assets/Prefabs/UI/DamageCanvas.prefab";
    private const string MapWindowPrefabPath = "Assets/Prefabs/UI/MapWindow.prefab";
    private const string FastTravelPointPrefabPath = "Assets/Prefabs/Interactables/NEWFT.prefab";
    private const string InteractPromptPrefabPath = "Assets/Prefabs/InteractPromptPrefab.prefab";
    private const string NavMeshPrefabPath = "Assets/Prefabs/NavMesh.prefab";
    private const string WorldMapStateAssetPath = "Assets/Scripts/FastTravel/WorldMapState.asset";
    private const string InputActionsPath = "Assets/Controls.inputactions";
    private const string AutoOnPlayPrefKey = "GDS2_SceneTestSetup_AutoOnPlay";

    private const float CameraOrthographicSize = 9f;
    private static readonly Color CameraBackgroundColor = new Color(0.1921569f, 0.3019608f, 0.4745098f);

    private const float GlobalLightIntensity = 1f;
    private const float GlobalLightFalloff = 0.5f;

    private const string ParticleDatabaseAssetPath = "Assets/Editor/ParticleDatabase.asset";

    private static GameObject _pendingPlayerPrefab;
    private static CameraFollow2D _pendingFollow;
    private static bool _pendingNavMesh;

    private static GameObject _rigMarker;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoOnPlay()
    {
        if (!Application.isPlaying) return;
        if (!EditorPrefs.GetBool(AutoOnPlayPrefKey, true)) return;

        Run(auto: true);
    }

    [MenuItem(MenuRoot + "/Run Now")]
    private static void RunNow() => Run(auto: false);

    [MenuItem(MenuRoot + "/Auto On Play")]
    private static void ToggleAutoOnPlay()
    {
        bool enabled = !EditorPrefs.GetBool(AutoOnPlayPrefKey, true);
        EditorPrefs.SetBool(AutoOnPlayPrefKey, enabled);
        Debug.Log($"[SceneTestSetup] Auto On Play is now {(enabled ? "enabled" : "disabled")}.");
    }

    [MenuItem(MenuRoot + "/Auto On Play", true)]
    private static bool ToggleAutoOnPlayValidate()
    {
        Menu.SetChecked(MenuRoot + "/Auto On Play", EditorPrefs.GetBool(AutoOnPlayPrefKey, true));
        return true;
    }

    [MenuItem(MenuRoot + "/Add Rig Marker")]
    private static void AddRigMarker()
    {
        if (SceneHasRigMarker())
        {
            Debug.Log($"[SceneTestSetup] The active scene already carries a '{RigMarkerName}' object - nothing added.");
            return;
        }

        new GameObject(RigMarkerName);
        Debug.Log($"[SceneTestSetup] Created '{RigMarkerName}' in '{SceneManager.GetActiveScene().name}' - this scene now auto-rigs on Play. Save the scene to keep the marker.");
    }

    [MenuItem(MenuRoot + "/Bake Particle Database")]
    private static void BakeParticleDatabaseMenu() => BakeParticleDatabase(force: true);

    private static void Run(bool auto)
    {
        ServiceComposition.Compose();
        BakeParticleDatabase(force: false);

        if (Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include) != null)
        {
            if (!auto) Debug.Log("[SceneTestSetup] Skipped - the scene already has a GameManager.");
            return;
        }
        if (Object.FindFirstObjectByType<Player>(FindObjectsInactive.Include) != null)
        {
            if (!auto) Debug.Log("[SceneTestSetup] Skipped - the scene already has a Player.");
            return;
        }
        if (GameObject.Find(MarkerName) != null)
        {
            if (!auto) Debug.Log($"[SceneTestSetup] Skipped - a '{MarkerName}' object already exists in the scene.");
            return;
        }

        if (auto && !SceneHasRigMarker()) return;

        string sceneName = SceneManager.GetActiveScene().name;
        bool playMode = Application.isPlaying;

        GameObject marker = new GameObject(MarkerName);
        marker.SetActive(false);
        GameManager gameManager = marker.AddComponent<GameManager>();
        marker.AddComponent<ServicesMonitor>();

        GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (playerPrefab != null)
        {
            SetPrivateField(gameManager, "playerPrefab", playerPrefab);
        }
        else
        {
            Debug.LogWarning($"[SceneTestSetup] Player prefab not found at '{PlayerPrefabPath}' - skipping player spawn.");
        }

        bool backgroundWired = false;
        if (Object.FindFirstObjectByType<ParallaxBackground>(FindObjectsInactive.Include) != null)
        {
            Debug.Log("[SceneTestSetup] Scene already has a ParallaxBackground - not wiring another one.");
        }
        else
        {
            GameObject parallaxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ParallaxBgPrefabPath);
            ParallaxBackground parallax = parallaxPrefab != null ? parallaxPrefab.GetComponent<ParallaxBackground>() : null;
            if (parallax != null)
            {
                SetPrivateField(gameManager, "backgroundPrefab", parallax);
                backgroundWired = true;
            }
            else
            {
                Debug.LogWarning($"[SceneTestSetup] Parallax background not found at '{ParallaxBgPrefabPath}' - no background will spawn.");
            }
        }

        SetPrivateField(gameManager, "currentState", GameManager.GameState.Game);

        SetPrivateField(gameManager, "preventPlayerDeath", true);

        bool particles = EnsureParticleSpawner(marker);
        bool camControls = EnsureCamControls(marker);
        bool fastTravelManager = EnsureFastTravelManager(marker);
        bool damageNumbers = EnsureDamageNumberSpawner(marker);
        bool gameDatabase = EnsureGameDatabase(marker);

        WorldMapStateSO mapState = CreateWorldMapStateCopy();

        _rigMarker = marker;
        marker.SetActive(true);

        CameraFollow2D follow = EnsureCamera(playerPrefab);

        bool globalLight = EnsureGlobalLight();

        bool uiManager = EnsureUIManager();
        bool hud = EnsureHud();
        bool eventSystem = EnsureEventSystem();
        bool fadeCanvas = EnsureFadeCanvas();
        bool interactionPopup = EnsureInteractionPopup();
        bool mapWindow = EnsureMapWindow(marker, mapState);

        bool navMesh = false;
        if (playerPrefab != null && playMode)
        {
            _pendingPlayerPrefab = playerPrefab;
            _pendingFollow = follow;
            _pendingNavMesh = true;
            EditorApplication.update += DeferredSpawnTick;
        }
        else
        {
            if (playerPrefab != null) SpawnPlayer(playerPrefab, follow, snapToGround: false);
            navMesh = EnsureNavMesh(marker);
        }

        bool fastTravelPoint = EnsureFastTravelPoint(mapState, sceneName);

        string summary = $"[SceneTestSetup] Test setup spawned for scene '{sceneName}':";
        summary += $"\n  - '{MarkerName}' GO: GameManager (IGameStateService / IGameConfigService / IGameFlowService, GameState.Game) + ServicesMonitor";
        summary += "\n  - preventPlayerDeath ON - damage applies (the bar drops) but the player cannot die in the test rig";
        summary += follow != null ? "\n  - CameraFollow2D ready" : "\n  - WARNING: no camera available";
        if (backgroundWired) summary += "\n  - Parallax background wired (GameManager.Awake spawns it under the marker)";
        if (particles) summary += "\n  - PSpawner (particle database from the baked editor asset)";
        if (camControls) summary += "\n  - CamControls (camera shake)";
        if (fastTravelManager) summary += "\n  - FastTravelManager (IFastTravelService)";
        if (damageNumbers) summary += "\n  - DamageNumberSpawner (DamageCanvas prefab - damage numbers over enemies, visible hit feedback)";
        if (gameDatabase) summary += "\n  - GameDatabase (six template DB assets wired - gem/weapon/gear/key/lore ID lookups resolve for loot, tooltips and combat gem mods)";
        if (globalLight) summary += "\n  - Global Light 2D (Global, intensity 1, white)";
        if (uiManager) summary += "\n  - UIManager (IUIService, Controls.inputactions wired) + UIGlobalInput (ESC closes open windows)";
        if (hud) summary += "\n  - HUD (overlay canvas; Player.Start binds it to the player)";
        if (eventSystem) summary += "\n  - EventSystem (InputSystemUIInputModule, default UI actions)";
        if (fadeCanvas) summary += "\n  - FadeCanvas (IFadeService - door / fast-travel / respawn fades work standalone)";
        if (interactionPopup) summary += "\n  - InteractionPopup (prompt icons above interactables; Player.Start binds it)";
        if (mapWindow) summary += "\n  - Map window (MapUIManager on an overlay canvas under the marker; zero nodes unlocked - fast travel disabled)";
        if (navMesh) summary += "\n  - NavMesh runtime bake stack (surface + MasterNavMeshController, WorldMaster config replicated)";
        if (fastTravelPoint) summary += "\n  - FastTravelPoint (scene had none - spawned beside the spawn point)";
        if (playerPrefab == null) summary += "\n  - WARNING: player prefab missing - no player spawned";
        else if (playMode) summary += "\n  - Player + NavMesh bake stack spawn in one frame at the scene's spawn anchor";
        Debug.Log(summary);
    }

    private static void SetPrivateField(Object target, string fieldName, object value)
    {
        System.Reflection.FieldInfo field = target.GetType().GetField(fieldName, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        if (field == null)
        {
            Debug.LogWarning($"[SceneTestSetup] Could not find the '{fieldName}' field on {target.GetType().Name} - that part of the rig will be missing.");
            return;
        }
        field.SetValue(target, value);
    }

    private static bool EnsureGlobalLight()
    {
        Light2D[] existingLights = Object.FindObjectsByType<Light2D>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Light2D existing in existingLights)
        {
            if (existing.lightType == Light2D.LightType.Global)
            {
                Debug.Log("[SceneTestSetup] Scene already has a global Light2D - not spawning another.");
                return false;
            }
        }

        GameObject lightGO = new GameObject("Global Light 2D");
        Light2D light = lightGO.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Global;
        light.intensity = GlobalLightIntensity;
        light.color = Color.white;
        light.falloffIntensity = GlobalLightFalloff;
        return true;
    }

    private static bool EnsureParticleSpawner(GameObject marker)
    {
        if (Object.FindFirstObjectByType<PSpawner>(FindObjectsInactive.Include) != null)
        {
            Debug.Log("[SceneTestSetup] Scene already has a PSpawner - not spawning another.");
            return false;
        }

        PSpawner spawner = marker.AddComponent<PSpawner>();

        List<PSpawner.ParticleMapping> database = FindParticleDatabase();
        if (database != null) SetPrivateField(spawner, "database", database);
        else Debug.LogWarning($"[SceneTestSetup] No particle database asset at '{ParticleDatabaseAssetPath}' - open a startup scene (ClickToStart/GameSetup/Bootstrap) and press Play once, or use Tools > GDS2 > Scene Test Setup > Bake Particle Database, then re-run this scene. Particle effects will not spawn until then.");

        return true;
    }

    private static List<PSpawner.ParticleMapping> FindParticleDatabase()
    {
        ParticleDatabaseAsset asset = AssetDatabase.LoadAssetAtPath<ParticleDatabaseAsset>(ParticleDatabaseAssetPath);
        if (asset == null || asset.entries == null || asset.entries.Count == 0) return null;

        return new List<PSpawner.ParticleMapping>(asset.entries);
    }

    private static void BakeParticleDatabase(bool force)
    {
        ParticleDatabaseAsset asset = AssetDatabase.LoadAssetAtPath<ParticleDatabaseAsset>(ParticleDatabaseAssetPath);
        if (asset != null && !force) return;

        PSpawner source = Object.FindFirstObjectByType<PSpawner>(FindObjectsInactive.Include);
        if (source == null)
        {
            if (force) Debug.LogWarning("[SceneTestSetup] The current scene has no PSpawner to bake from - the particle database asset was not touched.");
            return;
        }

        System.Reflection.FieldInfo field = typeof(PSpawner).GetField("database", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        if (field == null)
        {
            Debug.LogWarning("[SceneTestSetup] Could not find PSpawner's 'database' field - cannot bake the particle database.");
            return;
        }
        if (!(field.GetValue(source) is List<PSpawner.ParticleMapping> database) || database.Count == 0)
        {
            if (force) Debug.LogWarning("[SceneTestSetup] The current scene's PSpawner has an empty database - nothing to bake.");
            return;
        }

        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<ParticleDatabaseAsset>();
            asset.entries = new List<PSpawner.ParticleMapping>(database);
            AssetDatabase.CreateAsset(asset, ParticleDatabaseAssetPath);
            Debug.Log($"[SceneTestSetup] Baked particle database ({database.Count} entries) from the scene's PSpawner to '{ParticleDatabaseAssetPath}' - bare scenes copy from it.");
        }
        else
        {
            asset.entries = new List<PSpawner.ParticleMapping>(database);
            EditorUtility.SetDirty(asset);
            Debug.Log($"[SceneTestSetup] Re-baked particle database ({database.Count} entries) at '{ParticleDatabaseAssetPath}' from the scene's PSpawner.");
        }
        AssetDatabase.SaveAssets();
    }

    private static bool EnsureCamControls(GameObject marker)
    {
        if (Object.FindFirstObjectByType<CamControls>(FindObjectsInactive.Include) != null)
        {
            Debug.Log("[SceneTestSetup] Scene already has CamControls - not spawning another.");
            return false;
        }

        marker.AddComponent<CamControls>();
        return true;
    }

    private static bool EnsureDamageNumberSpawner(GameObject marker)
    {
        if (Object.FindFirstObjectByType<DamageNumberSpawner>(FindObjectsInactive.Include) != null)
        {
            Debug.Log("[SceneTestSetup] Scene already has a DamageNumberSpawner - not spawning another.");
            return false;
        }

        DamageNumberSpawner spawner = marker.AddComponent<DamageNumberSpawner>();

        GameObject canvasPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DamageCanvasPrefabPath);
        DamageNumber numberPrefab = canvasPrefab != null ? canvasPrefab.GetComponentInChildren<DamageNumber>() : null;
        if (numberPrefab != null) SetPrivateField(spawner, "damageNumberPrefab", numberPrefab);
        else Debug.LogWarning($"[SceneTestSetup] Damage canvas prefab not found at '{DamageCanvasPrefabPath}' - no damage numbers will spawn (hits still land).");

        return true;
    }

    private static bool EnsureGameDatabase(GameObject marker)
    {
        if (Object.FindFirstObjectByType<GameDatabase>(FindObjectsInactive.Include) != null)
        {
            Debug.Log("[SceneTestSetup] Scene already has a GameDatabase - not spawning another.");
            return false;
        }

        GameDatabase database = marker.AddComponent<GameDatabase>();
        SetDbAsset(database, "secondaryGemTemplateDB", "SecondaryGemTemplateDB");
        SetDbAsset(database, "gearTemplateDB", "GearTemplateDB");
        SetDbAsset(database, "primaryGemTemplateDB", "PrimaryGemTemplateDB");
        SetDbAsset(database, "weaponTemplateDB", "WeaponTemplateDB");
        SetDbAsset(database, "keyTemplateDB", "KeyTemplateDB");
        SetDbAsset(database, "loreItemTemplateDB", "LoreItemTemplateDB");
        return true;
    }

    private static void SetDbAsset(GameDatabase database, string fieldName, string assetType)
    {
        string[] guids = AssetDatabase.FindAssets($"t:{assetType}");
        if (guids.Length == 0)
        {
            Debug.LogWarning($"[SceneTestSetup] No {assetType} asset in the project - GameDatabase '{fieldName}' stays null and its ID lookups will return null.");
            return;
        }
        if (guids.Length > 1)
            Debug.LogWarning($"[SceneTestSetup] {guids.Length} {assetType} assets found - using '{AssetDatabase.GUIDToAssetPath(guids[0])}'; the rest are ignored.");
        SetPrivateField(database, fieldName, AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guids[0])));
    }

    private static bool EnsureUIManager()
    {
        if (Object.FindFirstObjectByType<GameUI.UIManager>(FindObjectsInactive.Include) != null)
        {
            Debug.Log("[SceneTestSetup] Scene already has a UIManager - not spawning another.");
            return false;
        }

        GameObject go = new GameObject("UIManager");
        go.SetActive(false);
        GameUI.UIManager manager = go.AddComponent<GameUI.UIManager>();

        UnityEngine.InputSystem.InputActionAsset actions = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>(InputActionsPath);
        if (actions != null) SetPrivateField(manager, "actionAsset", actions);
        else Debug.LogWarning($"[SceneTestSetup] Input actions asset not found at '{InputActionsPath}' - saved key rebinds may not load.");

        UnityEngine.InputSystem.InputAction pauseAction = actions != null ? actions.FindActionMap("Player")?.FindAction("Pause") : null;
        if (pauseAction != null)
        {
            GameUI.UIGlobalInput globalInput = go.AddComponent<GameUI.UIGlobalInput>();
            UnityEngine.InputSystem.InputActionReference pauseRef = UnityEngine.InputSystem.InputActionReference.Create(pauseAction);
            SetPrivateField(globalInput, "cancelAction", pauseRef);
            SetPrivateField(globalInput, "menuAction", pauseRef);
            Debug.Log("[SceneTestSetup] UIGlobalInput wired to Player/Pause - ESC closes open windows in bare scenes.");
        }
        else Debug.LogWarning($"[SceneTestSetup] No 'Player/Pause' action in '{InputActionsPath}' - spawning without UIGlobalInput (ESC will not close open windows).");

        go.SetActive(true);
        return true;
    }

    private static bool EnsureHud()
    {
        if (Object.FindFirstObjectByType<GameUI.PlayerHUD>(FindObjectsInactive.Include) != null)
        {
            Debug.Log("[SceneTestSetup] Scene already has a PlayerHUD - not spawning another.");
            return false;
        }

        GameObject hudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
        if (hudPrefab == null)
        {
            Debug.LogWarning($"[SceneTestSetup] HUD prefab not found at '{HudPrefabPath}' - no HUD spawned.");
            return false;
        }

        Object.Instantiate(hudPrefab);
        return true;
    }

    private static bool EnsureEventSystem()
    {
        if (Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>(FindObjectsInactive.Include) != null)
        {
            Debug.Log("[SceneTestSetup] Scene already has an EventSystem - not spawning another.");
            return false;
        }

        GameObject go = new GameObject("EventSystem");
        go.AddComponent<UnityEngine.EventSystems.EventSystem>();
        go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        return true;
    }

    private static bool EnsureFadeCanvas()
    {
        if (Object.FindFirstObjectByType<FadeCanvasController>(FindObjectsInactive.Include) != null)
        {
            Debug.Log("[SceneTestSetup] Scene already has a FadeCanvasController - not spawning another.");
            return false;
        }

        GameObject fadeGO = new GameObject("FadeCanvas");
        fadeGO.SetActive(false);
        fadeGO.AddComponent<RectTransform>();

        Canvas canvas = fadeGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;

        CanvasGroup group = fadeGO.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        GameObject imageGO = new GameObject("FadeImage");
        imageGO.transform.SetParent(fadeGO.transform, false);
        RectTransform imageRect = imageGO.AddComponent<RectTransform>();
        imageRect.anchorMin = Vector2.zero;
        imageRect.anchorMax = Vector2.one;
        imageRect.offsetMin = Vector2.zero;
        imageRect.offsetMax = Vector2.zero;
        Image image = imageGO.AddComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = false;

        int uiLayer = LayerMask.NameToLayer("UI");
        if (uiLayer != -1)
        {
            fadeGO.layer = uiLayer;
            imageGO.layer = uiLayer;
        }

        fadeGO.AddComponent<FadeCanvasController>();
        fadeGO.SetActive(true);
        return true;
    }

    private static bool EnsureInteractionPopup()
    {
        if (Object.FindFirstObjectByType<GameUI.InteractionPopup>(FindObjectsInactive.Include) != null)
        {
            Debug.Log("[SceneTestSetup] Scene already has an InteractionPopup - not spawning another.");
            return false;
        }

        GameObject iconPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(InteractPromptPrefabPath);
        if (iconPrefab == null)
        {
            Debug.LogWarning($"[SceneTestSetup] Interact prompt prefab not found at '{InteractPromptPrefabPath}' - no interaction prompts spawned.");
            return false;
        }

        GameObject go = new GameObject("InteractionPopup");
        go.SetActive(false);
        GameUI.InteractionPopup popup = go.AddComponent<GameUI.InteractionPopup>();
        SetPrivateField(popup, "iconPrefab", iconPrefab);

        SetPrivateField(popup, "iconOffset", new Vector2(0f, 0.65f));
        SetPrivateField(popup, "hoverHeight", 0.035f);
        SetPrivateField(popup, "hoverSpeed", 8f);
        SetPrivateField(popup, "combatOrderOffset", -3);
        SetPrivateField(popup, "combatAlpha", 0.5f);

        go.SetActive(true);
        return true;
    }

    private static bool EnsureFastTravelManager(GameObject marker)
    {
        if (Object.FindFirstObjectByType<FastTravelManager>(FindObjectsInactive.Include) != null)
        {
            Debug.Log("[SceneTestSetup] Scene already has a FastTravelManager - not spawning another.");
            return false;
        }

        marker.AddComponent<FastTravelManager>();
        return true;
    }

    private static bool EnsureNavMesh(GameObject marker)
    {
        if (marker == null)
        {
            Debug.LogWarning("[SceneTestSetup] The rig marker no longer exists - skipping the navmesh stack.");
            return false;
        }

        if (Object.FindFirstObjectByType<MasterNavMeshController>(FindObjectsInactive.Include) != null)
        {
            Debug.Log("[SceneTestSetup] Scene already has a MasterNavMeshController - not adding another.");
            return false;
        }

        NavMeshPlus.Components.NavMeshSurface surface =
            Object.FindFirstObjectByType<NavMeshPlus.Components.NavMeshSurface>(FindObjectsInactive.Include);
        if (surface == null)
        {
            GameObject navMeshPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NavMeshPrefabPath);
            if (navMeshPrefab == null)
            {
                Debug.LogWarning($"[SceneTestSetup] NavMesh prefab not found at '{NavMeshPrefabPath}' - no runtime navmesh will bake.");
                return false;
            }

            GameObject surfaceGO = Object.Instantiate(navMeshPrefab);
            surfaceGO.transform.SetParent(marker.transform, true);

            (Transform spawnAnchor, _) = FindSpawnPoint();
            if (spawnAnchor != null) surfaceGO.transform.position = spawnAnchor.position;

            surface = surfaceGO.GetComponent<NavMeshPlus.Components.NavMeshSurface>();
        }

        if (surface == null)
        {
            Debug.LogWarning("[SceneTestSetup] No NavMeshSurface component on the instantiated prefab - no runtime navmesh will bake.");
            return false;
        }

        surface.size = new Vector3(1000f, 10f, 1000f);
        surface.collectObjects = NavMeshPlus.Components.CollectObjects.Volume;
        surface.hideEditorLogs = true;
        surface.navMeshData = null;

        Transform background = surface.transform.Find("Background");
        if (background != null) background.localScale = new Vector3(100f, 100f, 1f);
        else Debug.LogWarning("[SceneTestSetup] The NavMesh prefab has no 'Background' child - baking without the fallback floor patch.");

        MasterNavMeshController controller = marker.AddComponent<MasterNavMeshController>();
        SetPrivateField(controller, "navMeshSurface", surface);
        SetPrivateField(controller, "obstacleLayer", new LayerMask { value = 64 });

        Debug.Log("[SceneTestSetup] NavMesh runtime bake stack added - the controller bakes around the player from the first play frame.");
        return true;
    }

    private static WorldMapStateSO CreateWorldMapStateCopy()
    {
        WorldMapStateSO asset = AssetDatabase.LoadAssetAtPath<WorldMapStateSO>(WorldMapStateAssetPath);
        if (asset == null)
        {
            Debug.LogWarning($"[SceneTestSetup] World map state not found at '{WorldMapStateAssetPath}' - the map window will not spawn.");
            return null;
        }

        WorldMapStateSO copy = Object.Instantiate(asset);

        copy.ResetState();

        return copy;
    }

    private static bool EnsureMapWindow(GameObject marker, WorldMapStateSO mapState)
    {
        MapUIManager existingMap = Object.FindFirstObjectByType<MapUIManager>(FindObjectsInactive.Include);
        if (existingMap != null)
        {
            if (mapState != null) SetPrivateField(existingMap, "worldMapState", mapState);
            Debug.Log($"[SceneTestSetup] Scene already has a MapUIManager - {(mapState != null ? "rewired it to the shared test copy (fast travel disabled)." : "left as-is (no map state to share).")}");
            return false;
        }
        if (mapState == null)
        {
            Debug.LogWarning("[SceneTestSetup] No map state available - skipping the map window.");
            return false;
        }

        GameObject mapPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MapWindowPrefabPath);
        if (mapPrefab == null)
        {
            Debug.LogWarning($"[SceneTestSetup] Map window prefab not found at '{MapWindowPrefabPath}' - no map spawned.");
            return false;
        }

        GameObject canvasGO = new GameObject("SceneTestMapCanvas");
        canvasGO.transform.SetParent(marker.transform, false);
        canvasGO.SetActive(false);

        Canvas canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        canvasGO.AddComponent<GraphicRaycaster>();

        GameObject mapGO = Object.Instantiate(mapPrefab, canvasGO.transform, false);
        SetPrivateField(mapGO.GetComponent<MapUIManager>(), "worldMapState", mapState);

        canvasGO.SetActive(true);
        return true;
    }

    private static bool EnsureFastTravelPoint(WorldMapStateSO mapState, string sceneName)
    {
        FastTravelPoint[] existing = Object.FindObjectsByType<FastTravelPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (existing.Length > 0)
        {
            if (mapState != null)
            {
                foreach (FastTravelPoint existingPoint in existing) SetPrivateField(existingPoint, "worldMapState", mapState);
                Debug.Log($"[SceneTestSetup] Scene already has {existing.Length} FastTravelPoint(s) - rewired their map state to the shared test copy (fast travel disabled).");
            }
            else
            {
                Debug.Log($"[SceneTestSetup] Scene already has {existing.Length} FastTravelPoint(s) - left as-is (no map state to share).");
            }
            return false;
        }

        if (mapState == null)
        {
            Debug.LogWarning("[SceneTestSetup] No map state and no fast travel point in the scene - skipping the point spawn.");
            return false;
        }

        GameObject pointPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FastTravelPointPrefabPath);
        if (pointPrefab == null)
        {
            Debug.LogWarning($"[SceneTestSetup] Fast travel point prefab not found at '{FastTravelPointPrefabPath}' - no point spawned.");
            return false;
        }

        (Transform anchor, _) = FindSpawnPoint();
        Vector3 position = (anchor != null ? anchor.position : Vector3.zero) + Vector3.right * 2f;

        GameObject pointGO = Object.Instantiate(pointPrefab, position, Quaternion.identity);
        pointGO.name = "FastTravelPoint";

        FastTravelPoint point = pointGO.GetComponent<FastTravelPoint>();
        FastTravelNodeSO node = ResolveNodeForScene(sceneName);
        if (node != null) SetPrivateField(point, "nodeData", node);
        SetPrivateField(point, "worldMapState", mapState);

        Debug.Log($"[SceneTestSetup] FastTravelPoint spawned at {position} with node '{(node != null ? node.displayName : "prefab default")}' (the scene had none).");
        return true;
    }

    private static FastTravelNodeSO ResolveNodeForScene(string sceneName)
    {
        foreach (FastTravelNodeSO node in FastTravelNodeResolver.GetAllNodes())
        {
            if (node != null && node.targetSceneName == sceneName) return node;
        }

        Debug.LogWarning($"[SceneTestSetup] No fast travel node targets scene '{sceneName}' - a spawned point keeps its prefab's default node.");
        return null;
    }

    private static void DeferredSpawnTick()
    {
        EditorApplication.update -= DeferredSpawnTick;

        GameObject prefab = _pendingPlayerPrefab;
        CameraFollow2D follow = _pendingFollow;
        bool spawnNavMesh = _pendingNavMesh;
        _pendingPlayerPrefab = null;
        _pendingFollow = null;
        _pendingNavMesh = false;

        if (prefab == null) return;
        if (!Application.isPlaying) return;

        SpawnPlayer(prefab, follow, snapToGround: true);

        if (spawnNavMesh) EnsureNavMesh(_rigMarker);
    }

    private static void SpawnPlayer(GameObject playerPrefab, CameraFollow2D follow, bool snapToGround)
    {
        (Transform anchor, string anchorLabel) = FindSpawnPoint();
        Vector3 position = anchor != null ? anchor.position : Vector3.zero;
        if (anchor == null)
        {
            Debug.LogWarning("[SceneTestSetup] No FastTravelSpawnAnchor or SceneAnchor found in the scene - spawning the player at the origin. Add a SceneAnchor to control the spawn point.");
        }

        GameObject player = Object.Instantiate(playerPrefab, position, Quaternion.identity);
        player.name = "Player";

        if (_rigMarker != null) player.transform.SetParent(_rigMarker.transform, true);

        if (snapToGround)
        {
            PlayerController controller = player.GetComponent<PlayerController>();
            if (controller != null) controller.SnapToGround();
        }

        PlayerEquipmentManager equipment = player.GetComponentInChildren<PlayerEquipmentManager>(true);
        bool combatLive = false;
        if (equipment != null)
        {
            equipment.ClearAllGear();
            equipment.ClearSecondaryGem();
            equipment.ClearWeapon();
            equipment.RegisterInspectorAssignedStartingGear();

            WeaponInstance weapon = equipment.EquippedWeapon;
            if (weapon == null)
                Debug.LogWarning("[SceneTestSetup] No starting weapon could be equipped - attacks will not hit anything. Check the 'startingWeapon' slot on Player.prefab's PlayerEquipmentManager.");
            else if (string.IsNullOrEmpty(weapon.InstTemplateID) || weapon.InstRolledRange <= 0f)
                Debug.LogWarning($"[SceneTestSetup] Starting weapon has an empty template ID or zero range ({weapon.InstRolledRange}) - attacks may not connect.");
            else
                combatLive = true;
        }
        else Debug.LogWarning("[SceneTestSetup] No PlayerEquipmentManager on the player prefab - no starting weapon will be equipped and attacks will not hit anything.");

        Player playerComponent = player.GetComponent<Player>();
        if (playerComponent != null && Services.TryGet(out IPlayerService playerService))
            playerService.Register(playerComponent);

        if (follow != null)
        {
            follow.SetTarget(player.transform);
            if (Application.isPlaying) follow.SnapToTarget();
        }

        Debug.Log($"[SceneTestSetup] Player spawned at {position} ({anchorLabel})."
            + (combatLive ? " Starting weapon equipped - combat is live." : " WARNING: no valid starting weapon - combat is NOT live."));
    }

    private static bool SceneHasRigMarker()
    {
        Transform[] candidates = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Transform candidate in candidates)
        {
            if (candidate.name == RigMarkerName) return true;
        }
        return false;
    }

    private static (Transform Anchor, string Label) FindSpawnPoint()
    {
        FastTravelSpawnAnchor fastTravelAnchor = Object.FindFirstObjectByType<FastTravelSpawnAnchor>(FindObjectsInactive.Include);
        if (fastTravelAnchor != null) return (fastTravelAnchor.transform, $"FastTravelSpawnAnchor '{fastTravelAnchor.AnchorID}'");

        SceneAnchor sceneAnchor = Object.FindFirstObjectByType<SceneAnchor>(FindObjectsInactive.Include);
        if (sceneAnchor != null) return (sceneAnchor.transform, $"SceneAnchor '{sceneAnchor.AnchorID}'");

        return (null, "origin fallback");
    }

    private static CameraFollow2D EnsureCamera(GameObject playerPrefab)
    {
        CameraFollow2D existing = Object.FindFirstObjectByType<CameraFollow2D>(FindObjectsInactive.Include);
        if (existing != null) return existing;

        Camera sceneCamera = Object.FindFirstObjectByType<Camera>(FindObjectsInactive.Include);
        if (sceneCamera != null)
        {
            if (sceneCamera.tag != "MainCamera") sceneCamera.tag = "MainCamera";
            return sceneCamera.gameObject.AddComponent<CameraFollow2D>();
        }

        GameObject cameraGO = new GameObject("Test Camera");
        cameraGO.tag = "MainCamera";
        Camera camera = cameraGO.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = CameraOrthographicSize;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = CameraBackgroundColor;
        camera.transform.position = new Vector3(0f, 0f, -10f);
        AddUniversalCameraData(cameraGO);

        bool listenerExists = Object.FindFirstObjectByType<AudioListener>(FindObjectsInactive.Include) != null;
        if (!listenerExists && playerPrefab != null)
        {
            listenerExists = playerPrefab.GetComponentsInChildren<AudioListener>(true).Length > 0;
        }
        if (!listenerExists) cameraGO.AddComponent<AudioListener>();

        return cameraGO.AddComponent<CameraFollow2D>();
    }

    private static void AddUniversalCameraData(GameObject cameraGO)
    {
        System.Type data = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
        if (data != null && cameraGO.GetComponent(data) == null) cameraGO.AddComponent(data);
    }
}
#endif
