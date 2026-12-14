using System.Collections.Generic;
using UnityEngine;

namespace Enemies
{
    // Static facade over the per-scene EnemyRegistry; keeps existing call sites unchanged.
    public static class EnemyCombatTracker
    {
        public static int TargetingCount => EnemyRegistry.Ensure().TargetingCount;
        public static IEnumerable<Enemy> TargetingEnemies => EnemyRegistry.Ensure().TargetingEnemies;

        public static void Register(Enemy enemy) => EnemyRegistry.Ensure().Register(enemy);
        public static void Unregister(Enemy enemy) => EnemyRegistry.Ensure().Unregister(enemy);
        public static void EnemyStartedTargeting(Enemy enemy) => EnemyRegistry.Ensure().EnemyStartedTargeting(enemy);
        public static void EnemyStoppedTargeting(Enemy enemy) => EnemyRegistry.Ensure().EnemyStoppedTargeting(enemy);

        public static int CollectUnengagedOnScreen(Camera cam, List<Enemy> results) =>
            EnemyRegistry.Ensure().CollectUnengagedOnScreen(cam, results);

        public static Rect GetCameraRect(Camera cam) => EnemyRegistry.GetCameraRect(cam);
    }
}