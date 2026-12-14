using System.Collections.Generic;
using UnityEngine;

namespace Enemies
{
    // Per-scene owner of enemy queue/sort/attack-slot/combat state; replaces the old static globals.
    public sealed class EnemyRegistry : MonoBehaviour
    {
        public static EnemyRegistry Instance { get; private set; }

        // Returns the per-scene registry, creating it on demand so callers never see a null Instance.
        public static EnemyRegistry Ensure()
        {
            if (Instance == null)
                new GameObject("EnemyRegistry").AddComponent<EnemyRegistry>();
            return Instance;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInstance() => Ensure();

        private readonly List<Enemy> sortedEnemies = new List<Enemy>();
        private readonly List<Enemy> queuedEnemies = new List<Enemy>();
        private readonly HashSet<Enemy> targetingEnemies = new HashSet<Enemy>();
        private readonly HashSet<Enemy> activeEnemies = new HashSet<Enemy>();
        private int activeAttackSlots;
        private readonly List<float> attackSlotCooldownEnds = new List<float>();

        public List<Enemy> SortedEnemies => sortedEnemies;
        public List<Enemy> QueuedEnemies => queuedEnemies;
        public List<float> AttackSlotCooldownEnds => attackSlotCooldownEnds;

        public int ActiveAttackSlots
        {
            get => activeAttackSlots;
            set => activeAttackSlots = value;
        }

        public int TargetingCount => targetingEnemies.Count;
        public IEnumerable<Enemy> TargetingEnemies => targetingEnemies;

        private void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Register(Enemy enemy)
        {
            if (enemy != null) activeEnemies.Add(enemy);
        }

        public void Unregister(Enemy enemy)
        {
            activeEnemies.Remove(enemy);
        }

        public void EnemyStartedTargeting(Enemy enemy)
        {
            bool wasEmpty = targetingEnemies.Count == 0;
            if (!targetingEnemies.Add(enemy)) return;

            if (wasEmpty)
                Services.Get<IMusicService>().SetTargetIntensity(0.8f);
            else
                Services.Get<IMusicService>().AddIntensity(0.1f);
        }

        public void EnemyStoppedTargeting(Enemy enemy)
        {
            if (!targetingEnemies.Remove(enemy)) return;

            if (targetingEnemies.Count == 0)
                Services.Get<IMusicService>().SetTargetIntensity(0.5f);
        }

        public int CollectUnengagedOnScreen(Camera cam, List<Enemy> results)
        {
            results?.Clear();
            if (cam == null || activeEnemies.Count == 0) return 0;

            Rect view = GetCameraRect(cam);
            int count = 0;

            foreach (Enemy enemy in activeEnemies)
            {
                if (enemy == null || !enemy.isActiveAndEnabled || targetingEnemies.Contains(enemy)) continue;

                EnemyContext ctx = enemy.Context;
                if (ctx == null || (ctx.Health != null && ctx.Health.CurrentHealth <= 0)) continue;

                Bounds body = EnemyTerrainProbe.GetBodyBounds(ctx);
                Rect rect = new Rect(body.min.x, body.min.y, body.size.x, body.size.y);
                if (!view.Overlaps(rect)) continue;

                count++;
                results?.Add(enemy);
            }

            return count;
        }

        public static Rect GetCameraRect(Camera cam)
        {
            if (cam.orthographic)
            {
                float height = cam.orthographicSize * 2f;
                float width = height * cam.aspect;
                Vector3 center = cam.transform.position;
                return new Rect(center.x - width * 0.5f, center.y - height * 0.5f, width, height);
            }

            float depth = Mathf.Abs(cam.transform.position.z);
            Vector3 min = cam.ViewportToWorldPoint(new Vector3(0f, 0f, depth));
            Vector3 max = cam.ViewportToWorldPoint(new Vector3(1f, 1f, depth));
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }
}