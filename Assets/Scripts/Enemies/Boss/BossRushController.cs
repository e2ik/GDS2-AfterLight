using System.Collections;
using UnityEngine;

namespace Enemies
{
    // Post-defeat rush fight + rematch-interactable visibility for one BossTrigger.
    // Plain class owned by BossTrigger; coroutines are run by the owner.
    public class BossRushController
    {
        private readonly BossTrigger owner;
        private bool rematchInteractableShown = true;

        public BossRushController(BossTrigger owner)
        {
            this.owner = owner;
        }

        public void Offer()
        {
            owner.SetRushOffered(true);
            UpdateRematchInteractable();
        }

        public bool StartFight(Player player)
        {
            if (!BossRushManager.IsActive || owner.BossSpawner == null || owner.Presentation.ActiveBoss != null || owner.RushStarting)
                return false;

            owner.Run(RushFightRoutine(player));
            return true;
        }

        public void End()
        {
            owner.SetRushFight(false);

            if (!owner.Presentation.DoorsLockedByThis && owner.ArenaColliders != null)
                owner.ArenaColliders.SetActive(false);

            owner.Presentation.ReleaseCamera();
        }

        public void PrepareRushArena()
        {
            if (owner.ArenaColliders != null)
                owner.ArenaColliders.SetActive(true);

            owner.Presentation.LockCamera();
        }

        public void UpdateRematchInteractable()
        {
            if (owner.RematchInteractable == null) return;

            bool show = BossRushManager.IsActive
                ? owner.RushOffered && owner.Presentation.ActiveBoss == null
                : owner.UseRematchInteractable
                  && owner.Presentation.ActiveBoss == null
                  && !owner.Presentation.DeathSequenceRunning
                  && BossTrigger.IsStoryFlagSet(owner.DefeatedFlag)
                  && !owner.BossPresent();

            if (show == rematchInteractableShown) return;
            rematchInteractableShown = show;
            owner.RematchInteractable.gameObject.SetActive(show);
        }

        private IEnumerator RushFightRoutine(Player player)
        {
            owner.SetRushStarting(true);
            owner.SetRushFight(true);
            owner.SetBossDefeated(false);
            owner.SetHasTriggered(false);
            owner.SetDefeatedBossObject(null);

            if (!owner.BossPresent())
                owner.BossSpawner.ForceRespawn();

            float waited = 0f;

            while (!owner.BossPresent() && waited < 3f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            owner.SetRushStarting(false);

            if (!owner.BossPresent())
            {
                Debug.LogWarning("[BossTrigger] Rush boss failed to spawn.");
                BossRushManager.Instance?.Fail();
                yield break;
            }

            owner.TriggerBossFightFromRush(player);
        }
    }
}