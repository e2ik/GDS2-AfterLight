using System.Collections;
using Enemies.ModuleScripts.Movement;
using UnityEngine;

namespace Enemies
{
    // Death and phase-freeze sequences extracted from Enemy.
    public static class EnemyDeathRunner
    {
        public static void PlayDeath(Enemy enemy)
        {
            enemy.LootTable?.SpawnInstance(enemy.transform.position,
                enemy.Context.Health != null ? enemy.Context.Health.ScalingScene : enemy.gameObject.scene);

            Freeze(enemy, false);

            if (enemy.HasDeathAnimation && enemy.Animator != null)
            {
                enemy.Animator.ResetTrigger(enemy.HitTrigger);
                enemy.Animator.ResetTrigger("Hurt");

                int deathHash = Animator.StringToHash(enemy.DeathStateName);
                if (enemy.Animator.HasState(0, deathHash))
                    enemy.Animator.Play(deathHash, 0, 0f);
                else
                    enemy.Animator.SetTrigger(enemy.DeathTrigger);

                enemy.StartCoroutine(PlayDeathAnimationThenDeactivate(enemy));
            }
            else
            {
                enemy.gameObject.SetActive(false);
            }
        }

        public static void Freeze(Enemy enemy, bool resetMovement)
        {
            if (enemy.BehaviorAgent != null)
                enemy.BehaviorAgent.enabled = false;

            if (!resetMovement && enemy.HasSpecialBossFreeze)
                enemy.Animator.SetTrigger("Freeze");

            enemy.Rb2D.linearVelocity = Vector2.zero;
            if (!resetMovement && enemy.DisableCollisionOnDeath)
                enemy.Rb2D.simulated = false;

            enemy.EndAttack();

            if (resetMovement)
            {
                enemy.Context.ApproachRetreat.Reset();
                MoveWindup.Reset(enemy.Context);
            }

            foreach (HitBox hitBox in enemy.GetComponentsInChildren<HitBox>())
                hitBox.Disable();

            AttackEvents events = enemy.Context.AttackEvents != null
                ? enemy.Context.AttackEvents
                : enemy.GetComponentInChildren<AttackEvents>();
            if (events != null)
                events.CloseParryWindow();
        }

        static IEnumerator PlayDeathAnimationThenDeactivate(Enemy enemy)
        {
            yield return null;

            float duration = GetDeathClipDuration(enemy);
            float elapsed = Time.deltaTime;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            enemy.gameObject.SetActive(false);
        }

        static float GetDeathClipDuration(Enemy enemy)
        {
            Animator animator = enemy.Animator;
            AnimatorStateInfo state = animator.IsInTransition(0)
                ? animator.GetNextAnimatorStateInfo(0)
                : animator.GetCurrentAnimatorStateInfo(0);

            if (state.IsName(enemy.DeathStateName) && state.length > 0f && !float.IsInfinity(state.length))
                return Mathf.Min(state.length, enemy.DeathAnimationTimeout);

            AnimatorClipInfo[] clips = animator.IsInTransition(0)
                ? animator.GetNextAnimatorClipInfo(0)
                : animator.GetCurrentAnimatorClipInfo(0);

            if (clips.Length > 0 && clips[0].clip != null)
            {
                float speed = Mathf.Abs(animator.speed * state.speed);
                float length = speed > 0.0001f ? clips[0].clip.length / speed : clips[0].clip.length;
                return Mathf.Min(length, enemy.DeathAnimationTimeout);
            }

            return enemy.DeathAnimationTimeout;
        }
    }
}