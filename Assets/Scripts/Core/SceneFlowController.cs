using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using Tutorial;
using Enemies.Cutscene;

// Orchestrates scene-flow coroutines (new game, load, credits, return-to-title, respawn, boss rush); GameManager delegates here.
public class SceneFlowController
{
    private readonly GameManager gm;

    public SceneFlowController(GameManager gm)
    {
        this.gm = gm;
    }

    public bool CreditsOpen { get; private set; }
    public bool CreditsFromTitle { get; private set; }

    public void NewGame()
    {
        PrefabSpawner.ClearDefeated();
        gm.StartCoroutine(NewGameRoutine());
    }

    public void LoadGame()
    {
        PrefabSpawner.ClearDefeated();
        gm.StartCoroutine(LoadGameRoutine());
    }

    public void LoadCredits()
    {
        if (CreditsOpen || string.IsNullOrEmpty(gm.CreditsSceneName)) return;
        gm.StartCoroutine(LoadCreditsRoutine());
    }

    public void PlayEndCredits(bool standardCredits = false)
    {
        if (CreditsOpen || string.IsNullOrEmpty(gm.CreditsSceneName)) return;
        gm.StartCoroutine(EndCreditsRoutine(standardCredits));
    }

    public void ReturnToTitle()
    {
        BossRushManager.Instance?.Abort();
        if (Services.TryGet(out IFastTravelService fastTravel)) fastTravel.CancelTravel();
        gm.StartCoroutine(ReturnToTitleRoutine());
    }

    public void ForceReloadAndRespawn(FastTravelNodeSO node, AreaSide side, System.Action onComplete)
    {
        if (node == null)
        {
            Debug.LogWarning("[SceneFlow] ForceReloadAndRespawn called with a null node.");
            onComplete?.Invoke();
            return;
        }

        gm.StartCoroutine(ForceReloadAndRespawnAtRoutine(node.targetSceneName, node.spawnAnchorID, side, onComplete));
    }

    public void ForceReloadAndRespawnAtStart(System.Action onComplete)
    {
        if (BossRushManager.IsActive)
        {
            BossRushManager.Instance.Fail();
            return;
        }

        gm.StartCoroutine(ForceReloadAndRespawnAtRoutine(gm.DefaultStartSceneName, gm.DefaultSpawnAnchorID, gm.DefaultStartAreaSide, onComplete));
    }

    public void StartBossRush()
    {
        Debug.Log($"[BossRush] Start pressed. CreditsOpen={CreditsOpen}, IsActive={BossRushManager.IsActive}, Sandbox={Services.TryGet(out ISaveService sm) && sm.IsSandBox}");
        if (CreditsOpen)
            return;

        PrefabSpawner.ClearDefeated();
        gm.StartCoroutine(BossRushRoutine());
    }

    private IEnumerator NewGameRoutine()
    {
        yield return LoadMasterSceneSingle();
        gm.UpdateHudVisibilityPublic();

        Services.Get<IFadeService>().FadeTo(1f, 0f);

        if (WillPlayIntroCutscene()) CutscenePlayer.Instance.SetCutsceneUIHidden(true);

        if (Services.TryGet(out IWorldStreamService streamer)) yield return streamer.PreloadScenes();

        yield return PlayIntroCutscene();

        gm.SpawnPlayerPublic();

        TutorialDirector.Instance?.AbortActiveSequence();
        TutorialDirector.Instance?.ClearCompletedSequences();
        LootDropHistory.Clear();

        gm.ClearPlayerInventoryPublic();
        gm.ClearPlayerEquipmentPublic();

        gm.Player.Equipment.RegisterInspectorAssignedStartingGear();

        ISaveService targetSaveManager = gm.Save;
        targetSaveManager.CreateNewSaveData();

        if (gm.WorldMapState != null)
            gm.WorldMapState.ResetState();

        if (Services.TryGet(out IFastTravelService fastTravel)) fastTravel.ClearLastVisitedNode();

        CameraRevealTrigger.ClearSessionTriggers();

        yield return LoadSceneAdditive(gm.DefaultStartSceneName);
        yield return null;

        gm.SetAreaSide(gm.DefaultStartAreaSide);
        gm.ApplyAreaSide(gm.DefaultStartAreaSide);

        gm.PlacePlayerAtAnchorPublic(gm.DefaultSpawnAnchorID);

        targetSaveManager.SaveProgressAtLocation(gm.DefaultStartSceneName, gm.DefaultSpawnAnchorID, gm.DefaultStartAreaSide);

        gm.SetStatePublic(GameManager.GameState.Game);

        if (CutscenePlayer.Instance != null) CutscenePlayer.Instance.SetCutsceneUIHidden(false);

        yield return Services.Get<IFadeService>().FadeIn(gm.StartupFadeDuration);
    }

    private IEnumerator LoadGameRoutine()
    {
        yield return LoadMasterSceneSingle();
        gm.UpdateHudVisibilityPublic();

        Services.Get<IFadeService>().FadeTo(1f, 0f);

        if (Services.TryGet(out IWorldStreamService streamer)) yield return streamer.PreloadScenes();

        gm.SpawnPlayerPublic();

        if (Services.TryGet(out IFastTravelService fastTravel)) fastTravel.ClearLastVisitedNode();

        TutorialDirector.Instance?.AbortActiveSequence();

        SaveData data = gm.Save.LoadGame();

        if (data == null)
        {
            Debug.LogWarning("[SceneFlow] No save data found — falling back to new game.");
            TutorialDirector.Instance?.ClearCompletedSequences();
            gm.ClearPlayerInventoryPublic();
            gm.ClearPlayerEquipmentPublic();
            gm.Player.Equipment.RegisterInspectorAssignedStartingGear();
            Services.Get<IMusicService>().SetAreaMusicForScene(gm.DefaultStartSceneName);

            yield return LoadSceneAdditive(gm.DefaultStartSceneName);
            yield return null;

            gm.SetAreaSide(gm.DefaultStartAreaSide);
            gm.ApplyAreaSide(gm.DefaultStartAreaSide);

            if (gm.WorldMapState != null) gm.WorldMapState.ResetState();
            gm.PlacePlayerAtAnchorPublic(gm.DefaultSpawnAnchorID);

            gm.SetStatePublic(GameManager.GameState.Game);

            yield return Services.Get<IFadeService>().FadeIn(gm.StartupFadeDuration);
            yield break;
        }

        gm.LoadPlayerInventoryPublic(data.inventoryData);
        gm.LoadPlayerEquipmentPublic(data);
        TutorialDirector.Instance?.LoadCompletedSequences(data.progress?.completedTutorialSequenceIDs);

        bool hasSavedLocation = data.progress != null
            && !string.IsNullOrEmpty(data.progress.lastVisitedSceneName)
            && !string.IsNullOrEmpty(data.progress.lastSpawnAnchorID);

        string sceneToLoad = hasSavedLocation ? data.progress.lastVisitedSceneName : gm.DefaultStartSceneName;
        string anchorToUse = hasSavedLocation ? data.progress.lastSpawnAnchorID : gm.DefaultSpawnAnchorID;

        Services.Get<IMusicService>().SetAreaMusicForScene(sceneToLoad);
        yield return LoadSceneAdditive(sceneToLoad);
        yield return null;

        AreaSide savedSide = hasSavedLocation ? data.progress.lastAreaSide : gm.DefaultStartAreaSide;
        gm.SetAreaSide(savedSide);
        gm.ApplyAreaSide(savedSide);

        if (data.progress != null && !string.IsNullOrEmpty(data.progress.lastInteractedFastTravelID))
        {
            FastTravelNodeSO lastNode = FastTravelNodeResolver.GetByID(data.progress.lastInteractedFastTravelID);
            if (lastNode != null)
            {
                if (Services.TryGet(out IFastTravelService travel)) travel.SetLastInteractedNode(lastNode);
            }
            else
            {
                Debug.LogWarning($"[SceneFlow] Could not resolve saved fast travel node ID '{data.progress.lastInteractedFastTravelID}'.");
            }
        }

        if (gm.WorldMapState != null && data.progress != null && data.progress.unlockedFastTravelIDs != null)
            gm.WorldMapState.LoadFromSaveIDs(data.progress.unlockedFastTravelIDs);
        else if (gm.WorldMapState != null)
            gm.WorldMapState.ResetState();

        gm.PlacePlayerAtAnchorPublic(anchorToUse);
        gm.SetStatePublic(GameManager.GameState.Game);

        if (gm.UnlockDynamicMusicOnLoad && hasSavedLocation && !KeepsMusicLocked(anchorToUse))
            MusicIntensityDriver.UnlockIntensity();

        yield return Services.Get<IFadeService>().FadeIn(gm.StartupFadeDuration);
    }

    private bool KeepsMusicLocked(string anchorID)
    {
        if (string.IsNullOrEmpty(anchorID)) return true;

        if (gm.KeepMusicLockedAnchors != null && System.Array.IndexOf(gm.KeepMusicLockedAnchors, anchorID) >= 0) return true;

        if (gm.KeepMusicLockedNodeIDs != null)
        {
            foreach (string nodeID in gm.KeepMusicLockedNodeIDs)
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
        gm.Save.CommitToDisk();
        gm.ReturningToTitle = true;

        if (Services.Get<IFadeService>().IsAvailable)
            yield return Services.Get<IFadeService>().FadeOut(gm.ReturnToTitleFadeDuration);

        gm.SetStatePublic(GameManager.GameState.Title);
        Services.Get<IMusicService>().PlayMenuMusic();

        gm.DestroyPlayer();

        if (Services.TryGet(out ISaveService endSaves)) endSaves.EndSandBox();

        AsyncOperation loadTitle = SceneManager.LoadSceneAsync(gm.TitleSceneName, LoadSceneMode.Single);
        while (!loadTitle.isDone)
            yield return null;

        gm.ReturningToTitle = false;
        CreditsOpen = false;

        if (Services.Get<IFadeService>().IsAvailable)
            yield return Services.Get<IFadeService>().FadeIn(gm.ReturnToTitleFadeDuration);
    }

    private IEnumerator LoadCreditsRoutine()
    {
        CreditsOpen = true;
        CreditsFromTitle = gm.CurrentState == GameManager.GameState.Title;

        EventSystem eventSystem = EventSystem.current;
        GameObject previousSelection = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
        if (eventSystem != null) eventSystem.enabled = false;

        if (Services.Get<IFadeService>().IsAvailable)
            yield return Services.Get<IFadeService>().FadeOut(gm.CreditsFadeDuration);

        List<CanvasGroup> hiddenGroups = new List<CanvasGroup>();
        List<float> hiddenAlphas = new List<float>();
        HideSceneCanvases(SceneManager.GetActiveScene(), hiddenGroups, hiddenAlphas);

        AsyncOperation load = SceneManager.LoadSceneAsync(gm.CreditsSceneName, LoadSceneMode.Additive);
        while (load != null && !load.isDone) yield return null;

        while (SceneManager.GetSceneByName(gm.CreditsSceneName).isLoaded) yield return null;

        for (int i = 0; i < hiddenGroups.Count; i++)
            if (hiddenGroups[i] != null) hiddenGroups[i].alpha = hiddenAlphas[i];

        if (!gm.ReturningToTitle && Services.Get<IFadeService>().IsAvailable)
            yield return Services.Get<IFadeService>().FadeIn(gm.CreditsFadeDuration);

        if (eventSystem != null)
        {
            eventSystem.enabled = true;
            if (previousSelection != null && previousSelection.activeInHierarchy) eventSystem.SetSelectedGameObject(previousSelection);
        }

        CreditsOpen = false;
        CreditsFromTitle = false;
    }

    private IEnumerator EndCreditsRoutine(bool standardCredits)
    {
        CreditsOpen = true;
        CreditsFromTitle = standardCredits;
        gm.Save.CommitToDisk();

        if (Services.Get<IFadeService>().IsAvailable)
            yield return Services.Get<IFadeService>().FadeOut(gm.CreditsFadeDuration);

        gm.SetStatePublic(GameManager.GameState.Title);

        gm.DestroyPlayer();

        AsyncOperation load = SceneManager.LoadSceneAsync(gm.CreditsSceneName, LoadSceneMode.Single);
        while (load != null && !load.isDone) yield return null;
    }

    private IEnumerator ForceReloadAndRespawnAtRoutine(string targetScene, string anchorID, AreaSide side, System.Action onComplete)
    {
        if (Services.Get<IFadeService>().IsAvailable)
            yield return Services.Get<IFadeService>().FadeOut(gm.RespawnFadeDuration);

        Scene masterScene = SceneManager.GetSceneByName(gm.MasterSceneName);
        if (masterScene.isLoaded)
            SceneManager.SetActiveScene(masterScene);

        Scene existingTargetScene = SceneManager.GetSceneByName(targetScene);
        if (existingTargetScene.isLoaded)
        {
            AsyncOperation forcedUnload = SceneManager.UnloadSceneAsync(existingTargetScene);
            if (forcedUnload != null)
                while (!forcedUnload.isDone)
                    yield return null;
        }

        List<Scene> scenesToUnload = new List<Scene>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (scene.name != gm.MasterSceneName && scene.name != targetScene && scene.isLoaded)
                scenesToUnload.Add(scene);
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
                while (!asyncUnload.isDone)
                    yield return null;
        }

        yield return LoadSceneAdditive(targetScene);
        yield return null;

        gm.SetAreaSide(side);
        gm.ApplyAreaSide(side);

        gm.PlacePlayerAtAnchorPublic(anchorID);

        gm.Save.SaveProgressAtLocation(targetScene, anchorID, side);

        IMusicService music = Services.Get<IMusicService>();

        if (music != null && !music.SetAreaMusicForScene(targetScene))
            music.ExitBossMusicToPrevious();

        onComplete?.Invoke();

        if (Services.Get<IFadeService>().IsAvailable)
            yield return Services.Get<IFadeService>().FadeIn(gm.RespawnFadeDuration);
    }

    private IEnumerator BossRushRoutine()
    {
        gm.Save?.BeginSandBox();

        yield return LoadMasterSceneSingle();
        gm.UpdateHudVisibilityPublic();
        Services.Get<IFadeService>().FadeTo(1f, 0f);

        BossRushManager rush = BossRushManager.Instance;
        Debug.Log($"[BossRush] Master loaded. Manager={(rush != null)}, IsActive={BossRushManager.IsActive}");

        if (rush == null)
        {
            Debug.LogError("[SceneFlow] No BossRushManager in the master scene");
            ReturnToTitle();
            yield break;
        }

        if (Services.TryGet(out IWorldStreamService streamer))
            yield return streamer.PreloadScenes();

        gm.SpawnPlayerPublic();

        TutorialDirector.Instance?.AbortActiveSequence();
        LootDropHistory.Clear();
        gm.ClearPlayerInventoryPublic();
        gm.ClearPlayerEquipmentPublic();
        gm.Player.Equipment.RegisterInspectorAssignedStartingGear();

        if (gm.WorldMapState != null)
            gm.WorldMapState.ResetState();

        if (Services.TryGet(out IFastTravelService fastTravel)) fastTravel.ClearLastVisitedNode();
        CameraRevealTrigger.ClearSessionTriggers();

        gm.SetStatePublic(GameManager.GameState.Game);
        rush.StartRush();
    }

    private IEnumerator LoadMasterSceneSingle()
    {
        AsyncOperation loadMaster = SceneManager.LoadSceneAsync(gm.MasterSceneName, LoadSceneMode.Single);
        while (!loadMaster.isDone)
            yield return null;

        Services.Get<IMusicService>().SetTargetIntensity(0.5f);
    }

    private IEnumerator LoadSceneAdditive(string sceneName)
    {
        if (Services.TryGet(out IWorldStreamService streamer) && streamer.ActivateResident(sceneName)) yield break;

        if (!SceneManager.GetSceneByName(sceneName).isLoaded)
        {
            AsyncOperation load = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            while (!load.isDone)
                yield return null;
        }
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

    private bool WillPlayIntroCutscene()
    {
        return !gm.SkipCutscenes && !string.IsNullOrEmpty(gm.IntroCutsceneFile) && CutscenePlayer.Instance != null;
    }

    private IEnumerator PlayIntroCutscene()
    {
        if (!WillPlayIntroCutscene())
        {
            Services.Get<IMusicService>().SetAreaMusicForScene(gm.DefaultStartSceneName);
            yield break;
        }

        IMusicService introMusic = Services.Get<IMusicService>();
        if (introMusic.IsAvailable)
        {
            introMusic.StopMusicForCutscene();
            introMusic.SetAreaMusicForScene(gm.DefaultStartSceneName);
            yield return new WaitForSecondsRealtime(introMusic.StopFadeDuration);
        }

        yield return CutscenePlayer.Instance.Play(gm.IntroCutsceneFile);

        Services.Get<IMusicService>().RestartMusic();
    }
}