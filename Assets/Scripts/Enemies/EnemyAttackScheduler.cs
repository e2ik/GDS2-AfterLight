using System.Collections.Generic;
using UnityEngine;

namespace Enemies
{
    // Owns the global attack-slot cap and the attacker queue; added to every Enemy in Awake.
    public class EnemyAttackScheduler : MonoBehaviour
    {
        Enemy _owner;
        bool _ignoreCap;
        float _reserveTimeout;
        bool _queueAttackers;
        float _queueSpacing;
        float _queueYieldTime;

        bool _holdsSlot;
        bool _extraSlotApproved;
        float _nextExtraRollTime;
        float _slotTakenTime;
        float _queueYieldUntil;
        bool _waitingInQueue;
        float _queueHoldDistance;
        bool _inQueue;

        public bool WaitingInQueue => _waitingInQueue;

        public void Init(Enemy owner, bool ignoreCap, float reserveTimeout, bool queueAttackers, float queueSpacing, float queueYieldTime)
        {
            _owner = owner;
            _ignoreCap = ignoreCap;
            _reserveTimeout = reserveTimeout;
            _queueAttackers = queueAttackers;
            _queueSpacing = queueSpacing;
            _queueYieldTime = queueYieldTime;
        }

        bool UsesAttackCap => !_ignoreCap && !_owner.IsBoss
                              && Services.TryGet(out IGameConfigService cfg) && cfg.MaxConcurrentAttackers > 0;

        public bool CanTakeAttackSlot()
        {
            if (_holdsSlot || !UsesAttackCap) return true;

            IGameConfigService cfg;
            if (!Services.TryGet(out cfg)) return true;

            EnemyRegistry reg = EnemyRegistry.Ensure();
            reg.AttackSlotCooldownEnds.RemoveAll(end => Time.time >= end);
            if (reg.ActiveAttackSlots + reg.AttackSlotCooldownEnds.Count < cfg.MaxConcurrentAttackers) return true;

            bool extraRoom = reg.ActiveAttackSlots < cfg.MaxConcurrentAttackers + cfg.MaxExtraAttackers;
            if (!extraRoom) return false;
            if (_extraSlotApproved) return true;
            if (cfg.ExtraAttackerChance <= 0f || Time.time < _nextExtraRollTime) return false;

            _nextExtraRollTime = Time.time + cfg.ExtraAttackerRollInterval;
            _extraSlotApproved = UnityEngine.Random.value < cfg.ExtraAttackerChance;
            return _extraSlotApproved;
        }

        public void TakeAttackSlot()
        {
            if (_holdsSlot || !UsesAttackCap) return;

            _holdsSlot = true;
            _extraSlotApproved = false;
            _slotTakenTime = Time.time;
            EnemyRegistry.Ensure().ActiveAttackSlots++;
        }

        public void ReleaseAttackSlot(bool useCooldown)
        {
            if (!_holdsSlot) return;

            _holdsSlot = false;
            EnemyRegistry.Ensure().ActiveAttackSlots = Mathf.Max(0, EnemyRegistry.Ensure().ActiveAttackSlots - 1);

            float cooldown = Services.TryGet(out IGameConfigService cfg) ? cfg.AttackSlotCooldown : 0f;
            if (useCooldown && cooldown > 0f) EnemyRegistry.Ensure().AttackSlotCooldownEnds.Add(Time.time + cooldown);
        }

        public void UpdateAttackSlotTimeout()
        {
            if (_holdsSlot && !_owner.IsAttacking && Time.time - _slotTakenTime > _reserveTimeout)
                ReleaseAttackSlot(false);
        }

        public void NotifyAttackEnded()
        {
            if (_queueAttackers) _queueYieldUntil = Time.time + _queueYieldTime;
        }

        public bool TrySelectAttack(List<AttackInstance> attacks, float aggroBlockUntil, bool holdsAttacks, out AttackInstance selected)
        {
            selected = null;
            if (_owner.IsAttacking) return false;
            if (holdsAttacks) return false;

            if (Time.time < aggroBlockUntil) return false;
            if (_waitingInQueue) return false;
            if (!CanTakeAttackSlot()) return false;

            float totalWeight = 0f;
            foreach (AttackInstance a in attacks)
            {
                if (a.IsValid && !a.ManualOnly) totalWeight += a.Weight;
            }
            if (totalWeight <= 0f) return false;

            float roll = UnityEngine.Random.value * totalWeight;
            float cumulative = 0f;

            foreach (AttackInstance attack in attacks)
            {
                if (!attack.IsValid || attack.ManualOnly) continue;
                cumulative += attack.Weight;

                if (roll <= cumulative)
                {
                    selected = attack;
                    TakeAttackSlot();
                    return true;
                }
            }

            return false;
        }

        public void UpdateAttackQueue(EnemyContext ctx)
        {
            _waitingInQueue = false;
            if (!_queueAttackers || _owner.IsAttacking || ctx.Target == null || !ctx.TargetVisible) return;

            float targetX = ctx.Target.position.x;
            float myOffset = _owner.transform.position.x - targetX;
            float closest = float.MaxValue;
            Enemy leader = null;

            foreach (Enemy other in EnemyRegistry.Ensure().QueuedEnemies)
            {
                if (other == null || !other.isActiveAndEnabled || other.Context == null) continue;
                if (other.Context.Target != ctx.Target || !other.Context.TargetVisible) continue;
                if (other.Context.Health != null && other.Context.Health.CurrentHealth <= 0) continue;
                if (!other.IsAttacking && Time.time < other.Scheduler.QueueYieldUntil) continue;

                float offset = other.transform.position.x - targetX;
                if (Mathf.Sign(offset) != Mathf.Sign(myOffset)) continue;

                float distance = Mathf.Abs(offset);
                if (other.IsAttacking) distance = -1f;

                if (distance < closest)
                {
                    closest = distance;
                    leader = other;
                }
            }

            if (leader == null || leader == _owner) return;

            _waitingInQueue = true;
            _queueHoldDistance = Mathf.Max(0f, Mathf.Abs(leader.transform.position.x - targetX)) + _queueSpacing;
        }

        public void ApplyQueueHold(EnemyContext ctx, Rigidbody2D body)
        {
            if (!_waitingInQueue || ctx.Target == null) return;

            float toTarget = ctx.Target.position.x - _owner.transform.position.x;
            bool movingToward = Mathf.Abs(body.linearVelocity.x) > 0.01f && Mathf.Sign(body.linearVelocity.x) == Mathf.Sign(toTarget);

            if (movingToward && Mathf.Abs(toTarget) <= _queueHoldDistance)
                body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
        }

        public float QueueYieldUntil => _queueYieldUntil;

        public void Reset()
        {
            _holdsSlot = false;
            _extraSlotApproved = false;
            _waitingInQueue = false;
        }

        void OnEnable()
        {
            if (_queueAttackers && !_inQueue) { EnemyRegistry.Ensure().QueuedEnemies.Add(_owner); _inQueue = true; }
        }

        void OnDisable()
        {
            if (_inQueue) { EnemyRegistry.Ensure().QueuedEnemies.Remove(_owner); _inQueue = false; }
        }
    }
}