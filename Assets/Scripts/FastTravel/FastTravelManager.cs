using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class FastTravelManager : MonoBehaviour, IFastTravelService
{
    [SerializeField] private float fadeDuration = 0.5f;

    private FastTravelNodeSO lastVisitedNode;

    public bool HasLastVisitedNode => lastVisitedNode != null;
    public bool IsTravelling { get; private set; }
    public event System.Action OnFastTravelComplete;

    private static FastTravelManager live;

    private void Awake()
    {
        if (live != null && live != this)
        {
            Destroy(gameObject);
            return;
        }
        live = this;
        DontDestroyOnLoad(gameObject);
        Services.Register<IFastTravelService>(this);
    }

    private void OnDestroy()
    {
        if (live == this) live = null;
        Services.Unregister<IFastTravelService>(this);
    }

    public void SetLastInteractedNode(FastTravelNodeSO node)
    {
        if (node == null) return;

        lastVisitedNode = node;

        if (Services.Get<ISaveService>().IsAvailable)
        {
            var saveData = Services.Get<ISaveService>().GetSaveData();
            if (saveData?.progress != null)
            {
                saveData.progress.lastInteractedFastTravelID = node.nodeID;
            }
        }
    }

    public void ClearLastVisitedNode()
    {
        lastVisitedNode = null;
    }

    public void TravelTo(FastTravelNodeSO node, bool recordProgress = true)
    {
        if (node == null) return;

        if(recordProgress)
            SetLastInteractedNode(node);

        if (IsTravelling) StopAllCoroutines();
        IsTravelling = true;
        StartCoroutine(FastTravelRoutine(node, recordProgress));
    }

    public void RespawnAtLastFastTravel()
    {
        if (BossRushManager.IsActive)
        {
            BossRushManager.Instance.Fail();
            return;
        }
        
        if (lastVisitedNode == null)
        {
            Debug.LogWarning("[FastTravelManager] No fast travel point visited this session; cannot respawn.");
            OnFastTravelComplete?.Invoke();
            return;
        }

        IGameFlowService flow;
        if (!Services.TryGet(out flow))
        {
            Debug.LogError("[FastTravelManager] IGameFlowService missing — cannot respawn.");
            OnFastTravelComplete?.Invoke();
            return;
        }

        flow.ForceReloadAndRespawn(lastVisitedNode, lastVisitedNode.destinationAreaSide, () => OnFastTravelComplete?.Invoke());
    }

    private IEnumerator FastTravelRoutine(FastTravelNodeSO destination, bool recordProgress)
    {
        try
        {
        if (Services.Get<IFadeService>().IsAvailable)
            yield return Services.Get<IFadeService>().FadeOut(fadeDuration);

        string targetScene = destination.targetSceneName;
        Services.Get<IMusicService>().SetAreaMusicForScene(targetScene);
        MusicIntensityDriver.UnlockIntensity();

        Scene masterScene = SceneManager.GetSceneByName("WorldMaster");
        if (masterScene.isLoaded)
        {
            SceneManager.SetActiveScene(masterScene);
        }

        bool activatedResident = false;
        if (Services.TryGet(out IWorldStreamService streamer))
            activatedResident = streamer.ActivateResident(targetScene);

        if (!activatedResident && !SceneManager.GetSceneByName(targetScene).isLoaded)
        {
            AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(targetScene, LoadSceneMode.Additive);
            while (!asyncLoad.isDone)
            {
                yield return null;
            }
            yield return null;
        }

        List<Scene> scenesToUnload = new List<Scene>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (scene.name != "WorldMaster" && scene.name != targetScene && scene.isLoaded)
            {
                scenesToUnload.Add(scene);
            }
        }

        foreach (Scene scene in scenesToUnload)
        {
            if (Services.TryGet(out IWorldStreamService residentStream) && residentStream.UsesResidentScenes)
            {
                residentStream.MakeResident(scene);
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

        GameObject player = GameObject.FindWithTag("Player");
        if (player != null)
        {
            if (Services.TryGet(out IGameStateService areaState))
            {
                areaState.SetAreaSide(destination.destinationAreaSide);
                areaState.ApplyAreaSide(destination.destinationAreaSide);
            }

            Transform anchorTransform = FindAnchorTransform(destination.spawnAnchorID);

            if (anchorTransform != null)
            {
                player.transform.position = anchorTransform.position;

                PlayerController controller = player.GetComponent<PlayerController>();
                if (controller != null) controller.SnapToGround();
                if (Services.TryGet(out IGameFlowService flow)) flow.ResetBackgroundParallax();

                CameraFollow2D cam = Services.Get<ICameraService>().Current;
                cam?.SnapToTarget();

                if(recordProgress)
                    Services.Get<ISaveService>().SaveProgressAtLocation(targetScene, destination.spawnAnchorID, destination.destinationAreaSide);
            }
            else
            {
                Debug.LogWarning($"[FastTravelManager] Could not find spawn anchor '{destination.spawnAnchorID}' inside scene '{targetScene}'.");
            }
        }
        else
        {
            Debug.LogWarning("[FastTravelManager] No GameObject tagged 'Player' found — cannot reposition on respawn.");
        }

        PrefabSpawner.ResetAllDefeated();

        if (Services.Get<IFadeService>().IsAvailable)
            yield return Services.Get<IFadeService>().FadeIn(fadeDuration);

        OnFastTravelComplete?.Invoke();
        }
        finally
        {
            IsTravelling = false;
        }
    }

    public Transform FindAnchorTransform(string anchorID)
    {
        FastTravelSpawnAnchor[] anchors = Object.FindObjectsByType<FastTravelSpawnAnchor>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None
        );

        foreach (var anchor in anchors)
        {
            if (anchor.AnchorID == anchorID)
            {
                anchor.gameObject.SetActive(true);
                return anchor.transform;
            }
        }

        Debug.LogWarning($"[FastTravelManager] Spawn anchor '{anchorID}' could not be found among {anchors.Length} total anchors.");
        return null;
    }

    public void CancelTravel()
    {
        StopAllCoroutines();
        IsTravelling = false;
    }
}