using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
#endif

[RequireComponent(typeof(SpriteRenderer))]
public class PrefabSpawner : MonoBehaviour
{
    [Header("Spawn Configuration")]
    [SerializeField] private GameObject prefabToSpawn;
    [SerializeField] private bool spawnOnStart = true;

    [Header("Proximity Gating")]
    [Tooltip("Spawn radius is derived from the main camera's view size (wider edge) plus this padding, so enemies only spawn just off-screen. Tune per spawner.")]
    [SerializeField] private float spawnPadding = 3f;
    [Tooltip("Set above 0 to use a fixed spawn radius instead of deriving one from the camera view. Set very large to effectively disable proximity gating.")]
    [SerializeField] private float fixedSpawnRadius = -1f;
    [Tooltip("Spawned enemies despawn once the player moves this far beyond the spawn radius (hysteresis so the two thresholds never fight at the boundary). Set very large to effectively disable distance despawn.")]
    [SerializeField] private float despawnPadding = 10f;

    [Header("Area Configuration")]
    [SerializeField] private AreaSide targetAreaSide = AreaSide.Exterior;

    [Header("Respawn")]
    [SerializeField] private bool respawnOnlyAfterRest = true;

    [Header("Spawn Prerequisite")] 
    [SerializeField] private string requiredDefeatedBossID;

    [Header("Boss")]
    [SerializeField] private bool stayDefeatedAfterBossWin = false;
    [SerializeField] private string bossID = "";
    private bool forcedSpawnAllowed;

    private static readonly HashSet<string> defeatedSpawners = new HashSet<string>();

    private GameObject spawnedEnemy;
    private GameObject pooledEnemy;
    private Enemies.EnemyHealth spawnedHealth;
    private Coroutine spawnCoroutine;
    private bool enemyAlive;
    private string spawnerKey;

    private const float AutoRadiusFallback = 16f;
    private static Camera cachedMainCamera;

    public GameObject SpawnedEnemy => spawnedEnemy;

    private bool PrerequisiteMet => BossRushManager.IsActive
                                    || string.IsNullOrEmpty(requiredDefeatedBossID)
                                    || Enemies.BossTrigger.IsStoryFlagSet(Enemies.BossTrigger.DefeatedFlagFor(requiredDefeatedBossID));
    public bool IsDefeated => (respawnOnlyAfterRest && defeatedSpawners.Contains(SpawnerKey)) || BossStaysDefeated;

    private bool BossStaysDefeated => stayDefeatedAfterBossWin && !forcedSpawnAllowed && !string.IsNullOrEmpty(bossID)
        && Enemies.BossTrigger.IsStoryFlagSet(Enemies.BossTrigger.DefeatedFlagFor(bossID));

    private string SpawnerKey
    {
        get
        {
            if (string.IsNullOrEmpty(spawnerKey))
            {
                Vector3 p = transform.position;
                spawnerKey = $"{gameObject.scene.name}:{Mathf.RoundToInt(p.x * 100f)}:{Mathf.RoundToInt(p.y * 100f)}:{targetAreaSide}";
            }
            return spawnerKey;
        }
    }

    public static void ResetAllDefeated()
    {
        defeatedSpawners.Clear();
        Services.Get<EventBus>().Publish(new DefeatedReset());
    }

    public static void ClearDefeated()
    {
        defeatedSpawners.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        defeatedSpawners.Clear();
        cachedMainCamera = null;
    }

    private void Awake()
    {
        if (prefabToSpawn == null)
        {
            Debug.LogWarning($"[PrefabSpawner] No prefab assigned on {gameObject.name}");
        }
        SpriteRenderer previewRenderer = GetComponent<SpriteRenderer>();
        if (previewRenderer != null)
        {
            previewRenderer.sprite = null;
        }

        Transform preview = transform.Find(PreviewName);
        if (preview != null) Destroy(preview.gameObject);
    }

    private const string PreviewName = "__SpawnPreview";

    private void OnEnable()
    {
        if (Services.TryGet(out EventBus bus)) bus.Subscribe<DefeatedReset>(HandleDefeatedReset);
    }

    private void Start()
    {
        if (spawnOnStart)
        {
            TrySpawn();
        }
    }

    private IGameStateService gameState;

    private void Update()
    {
        if (enemyAlive && spawnedEnemy == null)
            HandleEnemyKilled();

        if (gameState == null && !Services.TryGet(out gameState)) return;

        bool isCurrentArea = gameState.CurrentAreaSide == targetAreaSide;

        if (!isCurrentArea && spawnedEnemy != null)
        {
            DespawnEnemy();
        }
        else if (enemyAlive && spawnedEnemy != null && ShouldDespawnForDistance())
        {
            DespawnEnemy();
        }
        else if (isCurrentArea && spawnedEnemy == null && spawnCoroutine == null && !IsDefeated && PrerequisiteMet)
        {
            TrySpawn();
        }
    }

    private void HandleEnemyKilled()
    {
        enemyAlive = false;
        forcedSpawnAllowed = false;
        UnhookHealth();
        if (respawnOnlyAfterRest) defeatedSpawners.Add(SpawnerKey);
    }

    private void UnhookHealth()
    {
        if (spawnedHealth != null) spawnedHealth.OnDeath -= HandleEnemyKilled;
        spawnedHealth = null;
    }

    private void HandleDefeatedReset(DefeatedReset evt)
    {
        if (spawnedEnemy != null && spawnedEnemy.activeSelf && enemyAlive) return;
        if (Services.TryGet(out IGameStateService gameState) && gameState.CurrentAreaSide != targetAreaSide) return;

        DespawnEnemy();
        TrySpawn();
    }

    public void ForceRespawn()
    {
        forcedSpawnAllowed = true;
        defeatedSpawners.Remove(SpawnerKey);
        DespawnEnemy();
        TrySpawn();
    }

    private float ResolveSpawnRadius()
    {
        if (fixedSpawnRadius > 0f) return fixedSpawnRadius;

        if (cachedMainCamera == null) cachedMainCamera = Camera.main;
        Camera cam = cachedMainCamera;
        if (cam == null || !cam.orthographic) return AutoRadiusFallback;

        float halfWidth = cam.orthographicSize * cam.aspect;
        return Mathf.Max(halfWidth, cam.orthographicSize) + Mathf.Max(0f, spawnPadding);
    }

    private bool ProximityGateOpen()
    {
        if (!string.IsNullOrEmpty(bossID)) return true;
        if (forcedSpawnAllowed) return true;

        if (!Services.TryGet(out IPlayerService players) || players.Current == null) return false;

        Vector3 toPlayer = players.Current.transform.position - transform.position;
        toPlayer.z = 0f;

        float radius = ResolveSpawnRadius();
        return toPlayer.sqrMagnitude <= radius * radius;
    }

    private bool ShouldDespawnForDistance()
    {
        if (!string.IsNullOrEmpty(bossID)) return false;
        if (forcedSpawnAllowed) return false;

        if (!Services.TryGet(out IPlayerService players) || players.Current == null) return false;

        Vector3 toPlayer = players.Current.transform.position - transform.position;
        toPlayer.z = 0f;

        float radius = ResolveSpawnRadius() + Mathf.Max(0f, despawnPadding);
        return toPlayer.sqrMagnitude > radius * radius;
    }

    public void TrySpawn()
    {
        if (prefabToSpawn == null)
        {
            Debug.LogWarning($"[PrefabSpawner] No prefab assigned on {gameObject.name}");
            return;
        }

        if (spawnedEnemy != null) return;
        if (IsDefeated || !PrerequisiteMet) return;

        if (!Services.TryGet<IGameStateService>(out _)) return;

        if (!ProximityGateOpen()) return;

        if (spawnCoroutine != null)
        {
            StopCoroutine(spawnCoroutine);
        }

        spawnCoroutine = StartCoroutine(WaitAndSpawnRoutine());
    }

    public void DespawnEnemy()
    {
        if (spawnCoroutine != null)
        {
            StopCoroutine(spawnCoroutine);
            spawnCoroutine = null;
        }

        bool wasAlive = enemyAlive;
        enemyAlive = false;
        UnhookHealth();

        if (spawnedEnemy != null)
        {
            if (wasAlive && pooledEnemy == null)
            {
                spawnedEnemy.SetActive(false);
                pooledEnemy = spawnedEnemy;
            }
            else
            {
                Destroy(spawnedEnemy);
            }
            spawnedEnemy = null;
        }
    }

    private IEnumerator WaitAndSpawnRoutine()
    {
        IGameStateService gameState = Services.Get<IGameStateService>();

        if (Services.TryGet(out IWorldStreamService streamer))
        {
            while (streamer.IsAligning)
            {
                yield return null;
            }
        }

        if (gameState.CurrentAreaSide != targetAreaSide || IsDefeated || !PrerequisiteMet)
        {
            spawnCoroutine = null;
            yield break;
        }

        if (!gameObject.scene.isLoaded)
        {
            spawnCoroutine = null;
            yield break;
        }

        if (!ProximityGateOpen())
        {
            spawnCoroutine = null;
            yield break;
        }

        if (pooledEnemy != null)
        {
            spawnedEnemy = pooledEnemy;
            pooledEnemy = null;
            spawnedEnemy.SetActive(true);

            Enemies.Enemy pooled = spawnedEnemy.GetComponentInChildren<Enemies.Enemy>(true);
            pooled?.ResetForReuse();

            spawnedEnemy.transform.position = transform.position;
            spawnedEnemy.transform.rotation = transform.rotation;
        }
        else
        {
            spawnedEnemy = Instantiate(prefabToSpawn, transform.position, transform.rotation);
        }
        enemyAlive = true;

        spawnedHealth = spawnedEnemy.GetComponentInChildren<Enemies.EnemyHealth>(true);
        if (spawnedHealth != null)
        {
            spawnedHealth.SetOriginScene(gameObject.scene);
            spawnedHealth.OnDeath += HandleEnemyKilled;
        }

        Vector3 pos = spawnedEnemy.transform.position;
        spawnedEnemy.transform.position = new Vector3(pos.x, pos.y, 0f);

        Scene masterScene = SceneManager.GetActiveScene();
        if (spawnedEnemy.scene != masterScene)
        {
            SceneManager.MoveGameObjectToScene(spawnedEnemy, masterScene);
        }

        spawnCoroutine = null;
    }

    private void OnDisable()
    {
        if (Services.TryGet(out EventBus bus)) bus.Unsubscribe<DefeatedReset>(HandleDefeatedReset);
        DespawnEnemy();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (Application.isPlaying) return;

        EditorApplication.delayCall -= RebuildPreview;
        EditorApplication.delayCall += RebuildPreview;
    }

    private void RebuildPreview()
    {
        if (this == null || Application.isPlaying) return;
        if (PrefabUtility.IsPartOfPrefabAsset(this)) return;

        SpriteRenderer previewRenderer = GetComponent<SpriteRenderer>();
        if (previewRenderer != null) previewRenderer.sprite = null;

        Transform existing = transform.Find(PreviewName);
        if (existing != null) DestroyImmediate(existing.gameObject);

        if (prefabToSpawn == null) return;

        GameObject root = new GameObject(PreviewName);
        root.hideFlags = HideFlags.DontSave | HideFlags.HideInHierarchy | HideFlags.NotEditable;
        root.transform.SetParent(transform, false);
        root.layer = gameObject.layer;

        Matrix4x4 prefabToLocal = prefabToSpawn.transform.worldToLocalMatrix;

        foreach (SpriteRenderer source in prefabToSpawn.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (source.sprite == null || !source.enabled || !IsActiveInPrefab(source.transform)) continue;

            Matrix4x4 m = prefabToLocal * source.transform.localToWorldMatrix;

            GameObject part = new GameObject(source.name);
            part.hideFlags = root.hideFlags;
            part.layer = gameObject.layer;
            part.transform.SetParent(root.transform, false);
            part.transform.localPosition = m.GetColumn(3);
            part.transform.localRotation = m.rotation;
            Vector3 rootScale = prefabToSpawn.transform.lossyScale;
            Vector3 sourceScale = source.transform.lossyScale;
            part.transform.localScale = new Vector3(
                rootScale.x != 0f ? sourceScale.x / rootScale.x : sourceScale.x,
                rootScale.y != 0f ? sourceScale.y / rootScale.y : sourceScale.y,
                1f);

            SpriteRenderer copy = part.AddComponent<SpriteRenderer>();
            copy.sprite = source.sprite;
            copy.color = source.color;
            copy.flipX = source.flipX;
            copy.flipY = source.flipY;
            copy.sharedMaterial = source.sharedMaterial;
            copy.sortingLayerID = source.sortingLayerID;
            copy.sortingOrder = source.sortingOrder;
            copy.drawMode = source.drawMode;
            if (source.drawMode != SpriteDrawMode.Simple) copy.size = source.size;
        }

        SceneVisibilityManager.instance.DisablePicking(root, true);
    }

    private bool IsActiveInPrefab(Transform t)
    {
        for (Transform current = t; current != null; current = current.parent)
        {
            if (!current.gameObject.activeSelf) return false;
            if (current == prefabToSpawn.transform) break;
        }

        return true;
    }
#endif
}
