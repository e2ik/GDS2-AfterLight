using System.Collections.Generic;
using System.Collections;
using System.Linq;
using Enemies.ModuleScripts.Movement;
using FMODUnity;
using Unity.Behavior;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace Enemies
{
    [RequireComponent(typeof(EnemyHealth))]
    public class Enemy : MonoBehaviour
    {
        [SerializeField] private EnemyObservationSO observationSO;
        [SerializeField] private List<AttackInstance> attacks = new();
        [SerializeField] private LootTableDefinitionSO lootTable;

        [SerializeField] private BehaviorGraphAgent behaviorAgent;
        [SerializeField] private Animator animator;
        [SerializeField] private Rigidbody2D rb2D;
        [SerializeField] private float attackCooldown;
        [SerializeField] private float attackFailsafeDuration = 4f;
        [SerializeField] private float facingDeadZone = 0.15f;
        [SerializeField] private string placeholderClipName = "EmptyAttack";

        [Header("Terrain Checks")]
        [SerializeField] private bool preventLedgeFalls = true;
        [SerializeField] private bool ignoreTerrainChecks = false;
        [SerializeField] private LayerMask ledgeGroundMask;
        [SerializeField] private float ledgeCheckDistance = 0.5f;
        [SerializeField] private float ledgeCheckDepth = 1f;
        [SerializeField] private float wallCheckDistance = 0.3f;
        [SerializeField] private float wallCheckHeight = 0.1f;

        [Header("Sprite")]
        [SerializeField] private bool spriteFacesLeft = false;
        [SerializeField] private string[] facingLockStates = { "Attack" };
        [SerializeField] private float facingLockAfterAttack = 0f;

        [Header("Overlap Sorting")]
        [SerializeField] private bool raiseSortingWhenOverlapping = true;
        [SerializeField] private float overlapPadding = 0f;
        private static readonly List<Enemy> sortedEnemies = new List<Enemy>();
        private SortingGroup sortingGroup;
        private int baseSortingOrder;

        [Header("Attack Cap")]
        [SerializeField] private bool ignoreAttackCap = false;
        [SerializeField, Min(0.1f)] private float attackSlotReserveTimeout = 1f;
        private static int activeAttackSlots;
        private static readonly List<float> attackSlotCooldownEnds = new List<float>();
        private bool holdsAttackSlot;
        private float attackSlotTakenTime;
        private bool extraSlotApproved;
        private float nextExtraSlotRollTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAttackSlots()
        {
            activeAttackSlots = 0;
            attackSlotCooldownEnds.Clear();
        }

        [Header("Attack Queue")]
        [SerializeField] private bool queueAttackers = false;
        [SerializeField, Min(0f)] private float queueSpacing = 1.5f;
        [SerializeField, Min(0f)] private float queueYieldTime = 1.5f;
        private float queueYieldUntil;
        private static readonly List<Enemy> queuedEnemies = new List<Enemy>();
        private bool waitingInQueue;

        [Header("Movement Hitbox")]
        [SerializeField] private int moveHitDamage = 10;
        [SerializeField] private AttackForce moveHitForce = AttackForce.Medium;
        [SerializeField] private ParryDirection moveHitParryDirection = ParryDirection.Left;
        private bool moveHitboxArmed;
        

        [Header("Aggro")]
        [SerializeField] private bool stayStillUntilAggro = false;
        [SerializeField] private Vector2 aggroEffectOffset = Vector2.zero;
        [SerializeField] private bool aggroEffectFollowsEnemy = true;
        private ParticleSystem aggroEffect;
        [SerializeField, Min(0f)] private float aggroAttackDelay = 0.5f;
        private float aggroAttackBlockUntil;
        private bool hasAggroed;
        [SerializeField] private bool canDropAggro = true;
        [SerializeField] private float unreachableGiveUpDelay = 1.5f;
        [SerializeField, Min(0f)] private float targetBelowGiveUpDelay = 0.6f;
        [SerializeField, Min(0f)] private float targetBelowHeight = 1.5f;
        [SerializeField] private float reaggroCooldown = 3f;
        private float unreachableTimer;
        private float reaggroCooldownTimer;

        [Header("Stagger")]
        [SerializeField] private bool isStaggerImmune = false;
        [SerializeField] private bool staggerOnlyOnComboFinisher = true;
        [SerializeField] private float staggerImmunityDuration = 2f;
        [SerializeField] private float staggerStunDuration = 0.5f;
        [SerializeField] private float postStaggerAttackDelay = 0.5f;
        private float staggerImmunityTimer;
        private float staggerStunTimer;

        public bool IsStaggered => staggerStunTimer > 0f;

        [Header("Hit Reaction")]
        [SerializeField] private bool playHurtOnHit = true;
        [SerializeField] private string hitTrigger = "Hurt";
        private Coroutine hitTriggerResetRoutine;

        [Header("FMOD Events")]
        [SerializeField] private EventReference hitEvent;
        [SerializeField] private EventReference vulnerableHitEvent;
        [SerializeField] private EventReference blockedHitEvent;
        [SerializeField] private EventReference attackEvent;

        [Header("Damage Flash")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private HitFlash hitFlash;
        [SerializeField, ColorUsage(false, true)] private Color flashColor = Color.red;
        [SerializeField, ColorUsage(false, true)] private Color blockedFlashColor = Color.white;
        [SerializeField] private float flashDuration = 0.15f;
        private Coroutine flashRoutine;
        private Color baseColor;

        [Header("Projectile")] 
        [SerializeField] private Transform projectileSpawnPoint;

        [Header("Boss stuff")]
        [SerializeField] private BossBounds bossBounds;
        [SerializeField] private int attacksPerTeleport = 3;
        [SerializeField] private float teleportMinCooldown = 8f;
        [SerializeField] private bool canTeleport = false;
        [SerializeField] private bool teleportToTargetWhenOutOfRange = true;
        [SerializeField] private float outOfRangeTeleportDelay = 4f;
        [SerializeField, Range(0f, 1f)] private float teleportAfterDamagePercent = 0f;
        [SerializeField, Min(0.5f)] private float teleportInvulnerabilityFailsafe = 6f;
        private int attacksSinceLastTeleport;
        private int damageSinceTeleport;
        private float teleportCooldownTimer;
        private float outOfRangeTimer;
        

        [Header("Death")] 
        [SerializeField] private bool hasDeathAnimation = false;

        [SerializeField] private string deathTrigger = "Death";
        [SerializeField] private string deathStateName = "Death";
        [SerializeField] private float deathAnimationTimeout = 5f;
        [SerializeField] private bool hasSpecialBossFreeze = false;
        [SerializeField] private bool disableCollisionOnDeath = true;
        public EnemyContext Context { get; private set; }
        public bool IsAttacking { get; private set; }
        public bool AttackReady { get; private set; }
        public bool TeleportReady { get; private set; }
        public bool IsBoss => Context != null && Context.BossBounds != null;
        public int Phase => Context != null ? Context.Phase : 1;

        
        public bool InMoveWindupPhase => Context != null && Context.MoveWindup.InPhase;
        public bool UsesMoveWindup => Context != null && Context.MoveWindup.Settings != null && Context.MoveWindup.Settings.enabled;
        public bool IsMoveWindingUp => InMoveWindupPhase && Context.MoveWindup.WindingUp;
        public bool IsMoveMoving => InMoveWindupPhase && Context.MoveWindup.Moving;
        public bool IsMoveWindingDown => InMoveWindupPhase && Context.MoveWindup.WindingDown;
      

        private float attackCooldownTimer;
        private float attackStartedTime;
        private float facingLockedUntil;
        private bool wasTargetingPlayer;

        [Header("Perf")]
        [SerializeField] private float activeRadius = 40f;
        [SerializeField, Min(0.01f)] private float perceptionInterval = 0.1f;
        [SerializeField, Min(0.01f)] private float attackTickInterval = 0.05f;
        private float perceptionAccum;
        private float attackTickAccum;
        private float lastSpeed;
        private Transform cachedCamera;
        private bool inSortedEnemies;
        private bool inQueue;

        private bool IsIdleAndFar()
        {
            if (IsAttacking || hasAggroed || Context.TargetVisible) return false;
            if (cachedCamera == null && Camera.main != null) cachedCamera = Camera.main.transform;
            if (cachedCamera == null) return false;
            float r = activeRadius;
            return (transform.position - cachedCamera.position).sqrMagnitude > r * r;
        }

        private void OnEnable()
        {
            Context.Health.OnDamageTaken += OnDamaged;
            Context.Health.OnDeath += OnDeath;
            EnemyCombatTracker.Register(this);
            if (queueAttackers && !inQueue) { queuedEnemies.Add(this); inQueue = true; }
            if (raiseSortingWhenOverlapping) SetupOverlapSorting();
        }

        private void OnDisable()
        {
            Context.Health.OnDamageTaken -= OnDamaged;
            Context.Health.OnDeath -= OnDeath;
            EnemyCombatTracker.Unregister(this);
            EnemyCombatTracker.EnemyStoppedTargeting(this);
            if (Context.Health != null) Context.Health.Invulnerable = false;
            if (inQueue) { queuedEnemies.Remove(this); inQueue = false; }
            waitingInQueue = false;
            if (inSortedEnemies) { sortedEnemies.Remove(this); inSortedEnemies = false; }
            if (sortingGroup != null) sortingGroup.sortingOrder = baseSortingOrder;

            if (IsAttacking) MarkAttackEnded();
            ReleaseAttackSlot(false);
            extraSlotApproved = false;
        }

        public void ResetForReuse()
        {
            StopAllCoroutines();
            hitTriggerResetRoutine = null;

            if (Context != null)
            {
                if (Context.Health != null)
                {
                    Context.Health.RefreshHealthScaling();
                    Context.Health.DeferDeath = false;
                }

                Context.ApproachRetreat.Reset();
                MoveWindup.Reset(Context);
                DisarmMoveHitbox();
            }

            if (animator != null)
            {
                if (!string.IsNullOrEmpty(hitTrigger)) animator.ResetTrigger(hitTrigger);
                animator.ResetTrigger("Hurt");
            }

            hasAggroed = false;
            aggroAttackBlockUntil = 0f;
            unreachableTimer = 0f;
            reaggroCooldownTimer = 0f;
            staggerImmunityTimer = 0f;
            staggerStunTimer = 0f;
            attacksSinceLastTeleport = 0;
            damageSinceTeleport = 0;
            teleportCooldownTimer = 0f;
            outOfRangeTimer = 0f;
            attackCooldownTimer = 0f;
            attackStartedTime = 0f;
            facingLockedUntil = 0f;
            wasTargetingPlayer = false;

            if (rb2D != null)
            {
                rb2D.linearVelocity = Vector2.zero;
                rb2D.simulated = true;
            }
        }

        private bool UsesAttackCap => !ignoreAttackCap && !IsBoss
                                      && Services.TryGet(out IGameConfigService cfg) && cfg.MaxConcurrentAttackers > 0;

        private bool CanTakeAttackSlot()
        {
            if (holdsAttackSlot || !UsesAttackCap) return true;

            IGameConfigService cfg;
            if (!Services.TryGet(out cfg)) return true;

            attackSlotCooldownEnds.RemoveAll(end => Time.time >= end);
            if (activeAttackSlots + attackSlotCooldownEnds.Count < cfg.MaxConcurrentAttackers) return true;

            bool extraRoom = activeAttackSlots < cfg.MaxConcurrentAttackers + cfg.MaxExtraAttackers;
            if (!extraRoom) return false;
            if (extraSlotApproved) return true;
            if (cfg.ExtraAttackerChance <= 0f || Time.time < nextExtraSlotRollTime) return false;

            nextExtraSlotRollTime = Time.time + cfg.ExtraAttackerRollInterval;
            extraSlotApproved = UnityEngine.Random.value < cfg.ExtraAttackerChance;
            return extraSlotApproved;
        }

        private void TakeAttackSlot()
        {
            if (holdsAttackSlot || !UsesAttackCap) return;

            holdsAttackSlot = true;
            extraSlotApproved = false;
            attackSlotTakenTime = Time.time;
            activeAttackSlots++;
        }

        private void ReleaseAttackSlot(bool useCooldown)
        {
            if (!holdsAttackSlot) return;

            holdsAttackSlot = false;
            activeAttackSlots = Mathf.Max(0, activeAttackSlots - 1);

            float cooldown = Services.TryGet(out IGameConfigService cfg) ? cfg.AttackSlotCooldown : 0f;
            if (useCooldown && cooldown > 0f) attackSlotCooldownEnds.Add(Time.time + cooldown);
        }

        private void UpdateAttackSlotTimeout()
        {
            if (holdsAttackSlot && !IsAttacking && Time.time - attackSlotTakenTime > attackSlotReserveTimeout)
                ReleaseAttackSlot(false);
        }


        private void Awake()
        {
            var overrideController = new AnimatorOverrideController(animator.runtimeAnimatorController);
            animator.runtimeAnimatorController = overrideController;

            var overridesList = new List<KeyValuePair<AnimationClip, AnimationClip>>(overrideController.overridesCount);
            overrideController.GetOverrides(overridesList);
            AnimationClip placeholderClip =
                overridesList.FirstOrDefault(pair => pair.Key.name == placeholderClipName).Key;

            if (placeholderClip == null)
                Debug.LogError($"{name}: no clip named '{placeholderClipName}' found in the base Animator Controller");

            Context = new EnemyContext()
            {
                Self = transform,
                Body = rb2D,
                Health = GetComponent<EnemyHealth>(),
                Behavior = behaviorAgent,
                Animator = animator,
                OverrideController = overrideController,
                PlaceholderClip = placeholderClip,
                BossBounds = bossBounds,
                SpriteRenderer = spriteRenderer,
                AttackEvents = GetComponentInChildren<AttackEvents>(true),
                FacingRight = true
            };

            Context.AttackStopDistance = attacks.Count > 0 ? attacks.Min(a => a.Attack.Range) : 0.1f;
            Context.HomePosition = transform.position;
            Context.NavPath = new NavMeshPath();
            Context.NoiseSeed = UnityEngine.Random.value * 1000f;
            Context.IgnoreTerrainChecks = ignoreTerrainChecks;
            Context.ProjectileSpawnPoint = projectileSpawnPoint;
            ApplyTerrainSettings();

            if (spriteRenderer == null)
                Debug.LogError($"{name}: no sprite renderer found");
            else
                baseColor = spriteRenderer.color;

            if (hitFlash == null && spriteRenderer != null)
                hitFlash = spriteRenderer.GetComponent<HitFlash>();

        }

        private void Update()
        {
            if (IsIdleAndFar()) return;

            Context.IgnoreTerrainChecks = ignoreTerrainChecks;
            ApplyTerrainSettings();

            bool teleportStuck = !float.IsNegativeInfinity(Context.TeleportStartedTime)
                && Time.time - Context.TeleportStartedTime > teleportInvulnerabilityFailsafe
                && (Context.Health == null || Context.Health.CurrentHealth > 0);

            if (teleportStuck && Context.Body != null && !Context.Body.simulated)
            {
                Context.Body.simulated = true;
                if (Context.SpriteRenderer != null) Context.SpriteRenderer.enabled = true;
            }

            if (Context.Health != null && Context.Health.Invulnerable && Time.time - Context.TeleportStartedTime > teleportInvulnerabilityFailsafe)
            {
                Context.Health.Invulnerable = false;
                Context.TeleportStartedTime = float.NegativeInfinity;
            }

            if (IsAttacking && Context.Target != null) Context.TimeSinceTargetSeen = 0f;
            perceptionAccum += Time.deltaTime;
            if (perceptionAccum >= perceptionInterval)
            {
                observationSO.Tick(Context, perceptionAccum);
                perceptionAccum = 0f;
            }

            if (reaggroCooldownTimer > 0f)
            {
                reaggroCooldownTimer -= Time.deltaTime;
                Context.Target = null;
                Context.TargetVisible = false;
            }

            if (IsBoss && canDropAggro && Context.Target != null && !IsInsideBossBounds(Context.Target.position))
                DropAggro();

            bool isTargetingPlayer = Context.TargetVisible;
            if (isTargetingPlayer != wasTargetingPlayer)
            {
                if(isTargetingPlayer)
                {
                    EnemyCombatTracker.EnemyStartedTargeting(this);
                    hasAggroed = true;
                    // can spawn aggro here
                    aggroEffect = PSpawner.Spawn("Aggro", GetAggroEffectPosition(true));
                    aggroAttackBlockUntil = Time.time + aggroAttackDelay;
                    Tutorial.TutorialEvents.Raise(Tutorial.TutorialEvents.EnemyAggroed);
                }
                else
                    EnemyCombatTracker.EnemyStoppedTargeting(this);
                    // can spawn deaggro here

                wasTargetingPlayer = isTargetingPlayer;
            }

            bool facingLocked = IsFacingLocked();

            if (!facingLocked && Context.TargetVisible && Context.Target != null)
                FaceTowards(Context.Target.position.x);

            if (!facingLocked)
                ApplyFacing();

            float speed = Mathf.Abs(Context.Body.linearVelocityX);
            if (Mathf.Abs(speed - lastSpeed) > 0.01f)
            {
                lastSpeed = speed;
                animator.SetFloat("Speed", speed);
            }

            attackCooldownTimer = Mathf.Max(0, attackCooldownTimer - Time.deltaTime);
            staggerImmunityTimer = Mathf.Max(0, staggerImmunityTimer - Time.deltaTime);
            staggerStunTimer = Mathf.Max(0, staggerStunTimer - Time.deltaTime);
            teleportCooldownTimer = Mathf.Max(0, teleportCooldownTimer - Time.deltaTime);

            if (IsAttacking && Time.time - attackStartedTime >= attackFailsafeDuration)
            {
                Debug.LogWarning($"{name}: attack never reported finishing, ending it after {attackFailsafeDuration}s.");
                MarkAttackEnded();
            }

            bool attackReady = IsAttacking;
            bool usableAttackInRange = false;
            bool anyAttackInRange = false;
            bool allAttacksOnCooldown = true;

            attackTickAccum += Time.deltaTime;
            bool tickAttacks = attackTickAccum >= attackTickInterval;

            foreach (AttackInstance attack in attacks)
            {
                if (tickAttacks) attack.Tick(Context, attackTickAccum);

                if (attack.ManualOnly) continue;

                if (attack.InRangeIfUsable) anyAttackInRange = true;

                if (!attack.OnCooldown)
                {
                    allAttacksOnCooldown = false;
                    if (attack.InRangeIfUsable) usableAttackInRange = true;
                }

                if (!IsAttacking && attackCooldownTimer <= 0 && Context.CanReachTarget && attack.IsValid)
                    attackReady = true;
            }

            if (tickAttacks) attackTickAccum = 0f;

            Context.TargetInRange = usableAttackInRange || (allAttacksOnCooldown && anyAttackInRange);

            UpdateUnreachableGiveUp();
            if (!Context.TargetVisible) attackReady = IsAttacking;
            if (Context.ApproachRetreat.Active || Context.MoveWindup.HoldsAttacks)
                attackReady = IsAttacking;
            
            if (Time.time < aggroAttackBlockUntil) attackReady = IsAttacking;
            UpdateAttackQueue();
            if (waitingInQueue) attackReady = IsAttacking;
            UpdateAttackSlotTimeout();
            if (!IsAttacking && !CanTakeAttackSlot()) attackReady = false;
            
            UpdateMoveHitbox();

            AttackReady = attackReady;

            UpdateOutOfRangeTimer();
            bool forceTeleport = IsBoss && teleportToTargetWhenOutOfRange && outOfRangeTeleportDelay > 0f && outOfRangeTimer >= outOfRangeTeleportDelay
                                 && teleportCooldownTimer <= 0f;
            bool damageTeleport = teleportAfterDamagePercent > 0f && Context.Health != null
                                  && damageSinceTeleport >= Context.Health.MaxHealth * teleportAfterDamagePercent;
            bool teleportReady = canTeleport && (forceTeleport || damageTeleport
                || (attacksSinceLastTeleport >= attacksPerTeleport && teleportCooldownTimer <= 0f));
            Context.ForceTeleportNearTarget = canTeleport && forceTeleport && !damageTeleport;
            TeleportReady = IsBoss && teleportReady;

            if (!blackboardInitialized)
            {
                blackboardInitialized = true;
                lastTargetVisible = !Context.TargetVisible;
                lastAttackReady = !attackReady;
                lastTeleportReady = !teleportReady;
                lastTargetPosition = new Vector2(float.NaN, float.NaN);
            }

            if (lastTargetVisible != Context.TargetVisible)
            {
                lastTargetVisible = Context.TargetVisible;
                behaviorAgent.BlackboardReference.SetVariableValue("TargetVisible", Context.TargetVisible);
            }

            if (lastTargetPosition != Context.TargetPosition)
            {
                lastTargetPosition = Context.TargetPosition;
                behaviorAgent.BlackboardReference.SetVariableValue("TargetPosition", Context.TargetPosition);
            }

            if (lastAttackReady != attackReady)
            {
                lastAttackReady = attackReady;
                behaviorAgent.BlackboardReference.SetVariableValue("AttackReady", attackReady);
            }

            if (lastTeleportReady != teleportReady)
            {
                lastTeleportReady = teleportReady;
                behaviorAgent.BlackboardReference.SetVariableValue("TeleportReady", teleportReady);
            }

            if (lastSelf != gameObject)
            {
                lastSelf = gameObject;
                behaviorAgent.BlackboardReference.SetVariableValue("Self", gameObject);
            }
        }

        private bool blackboardInitialized;
        private bool lastTargetVisible;
        private Vector2 lastTargetPosition;
        private bool lastAttackReady;
        private bool lastTeleportReady;
        private GameObject lastSelf;

        private void FixedUpdate()
        {
            ApplyQueueHold();
            
            if (IsBoss)
                KeepInsideBossBounds();

            if (!preventLedgeFalls || Context.GroundMask == 0 || Context.IgnoreTerrainChecks) return;

            Vector2 velocity = rb2D.linearVelocity;
            if (Mathf.Abs(velocity.x) < 0.01f) return;
            if (!EnemyTerrainProbe.HasGroundBelow(Context)) return;

            int dir = velocity.x > 0f ? 1 : -1;
            if (!EnemyTerrainProbe.HasGroundAhead(Context, dir))
            {
                rb2D.linearVelocity = new Vector2(0f, velocity.y);
            }
        }

        private void ApplyTerrainSettings()
        {
            if (Context == null) return;

            if (Context.GroundMask == ledgeGroundMask
                && Context.EdgeCheckDistance == ledgeCheckDistance
                && Context.GroundCheckDepth == ledgeCheckDepth
                && Context.WallCheckDistance == wallCheckDistance
                && Context.WallCheckHeight == wallCheckHeight) return;

            Context.GroundMask = ledgeGroundMask;
            Context.EdgeCheckDistance = ledgeCheckDistance;
            Context.GroundCheckDepth = ledgeCheckDepth;
            Context.WallCheckDistance = wallCheckDistance;
            Context.WallCheckHeight = wallCheckHeight;
        }

        private void KeepInsideBossBounds()
        {
            Vector2 velocity = rb2D.linearVelocity;
            if (Mathf.Abs(velocity.x) < 0.01f) return;

            Bounds arena = Context.BossBounds.WorldBounds;
            Bounds body = EnemyTerrainProbe.GetBodyBounds(Context);
            float step = velocity.x * Time.fixedDeltaTime;

            bool leavingLeft = velocity.x < 0f && body.min.x + step < arena.min.x;
            bool leavingRight = velocity.x > 0f && body.max.x + step > arena.max.x;

            if (leavingLeft || leavingRight)
            {
                rb2D.linearVelocity = new Vector2(0f, velocity.y);
                Context.LastChaseBlockedTime = Time.time;
            }
        }

        private bool IsInsideBossBounds(Vector2 point)
        {
            Bounds arena = Context.BossBounds.WorldBounds;
            return point.x >= arena.min.x && point.x <= arena.max.x
                && point.y >= arena.min.y && point.y <= arena.max.y;
        }

        public void RunMovement(EnemyMovementSO module, float dt)
        {
            bool isTeleport = module is TeleportMovementSO;

            if (IsStaggered && !isTeleport)
            {
                Context.ApproachRetreat.Finish();
                MoveWindup.Reset(Context);
                rb2D.linearVelocity = new Vector2(0f, rb2D.linearVelocity.y);
                return;
            }

            if (stayStillUntilAggro && !hasAggroed && !isTeleport)
            {
                MoveWindup.Reset(Context);
                rb2D.linearVelocity = new Vector2(0f, rb2D.linearVelocity.y);
                return;
            }

            if (isTeleport)
            {
                Context.ApproachRetreat.Finish();
                MoveWindup.Reset(Context);
            }

            module.Tick(Context, dt);
        }

        private void UpdateAttackQueue()
        {
            waitingInQueue = false;
            if (!queueAttackers || IsAttacking || Context.Target == null || !Context.TargetVisible) return;

            float targetX = Context.Target.position.x;
            float myOffset = transform.position.x - targetX;
            float myDistance = Mathf.Abs(myOffset);
            float closest = float.MaxValue;
            Enemy leader = null;

            foreach (Enemy other in queuedEnemies)
            {
                if (other == null || !other.isActiveAndEnabled || other.Context == null) continue;
                if (other.Context.Target != Context.Target || !other.Context.TargetVisible) continue;
                if (other.Context.Health != null && other.Context.Health.CurrentHealth <= 0) continue;
                if (!other.IsAttacking && Time.time < other.queueYieldUntil) continue;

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

            if (leader == null || leader == this) return;

            waitingInQueue = true;
            queueHoldDistance = Mathf.Max(0f, Mathf.Abs(leader.transform.position.x - targetX)) + queueSpacing;
        }

        private float queueHoldDistance;

        private void ApplyQueueHold()
        {
            if (!waitingInQueue || Context.Target == null) return;

            float toTarget = Context.Target.position.x - transform.position.x;
            bool movingToward = Mathf.Abs(rb2D.linearVelocity.x) > 0.01f && Mathf.Sign(rb2D.linearVelocity.x) == Mathf.Sign(toTarget);

            if (movingToward && Mathf.Abs(toTarget) <= queueHoldDistance)
                rb2D.linearVelocity = new Vector2(0f, rb2D.linearVelocity.y);
        }
        

        private void UpdateMoveHitbox()
        {
            bool inPhase = Context.MoveWindup.InPhase && !IsAttacking;
            if (inPhase && !moveHitboxArmed) ArmMoveHitbox();
            else if (!inPhase) DisarmMoveHitbox();
        }

        private void ArmMoveHitbox()
        {
            moveHitboxArmed = true;

            AttackEvents events = Context.AttackEvents;
            if (events == null) return;

            events.CurrentDamage = moveHitDamage;
            events.CurrentAttackForce = moveHitForce;
            events.CurrentParryDirection = moveHitParryDirection;
        }

        public bool TryGetMoveHitValues(out int damage, out AttackForce force, out ParryDirection direction)
        {
            damage = moveHitDamage;
            force = moveHitForce;
            direction = moveHitParryDirection;
            return !IsAttacking && InMoveWindupPhase;
        }

        private void DisarmMoveHitbox()
        {
            if (!moveHitboxArmed) return;

            moveHitboxArmed = false;
            Context.AttackEvents?.DisableHitbox();
        }

        public void SetBossBounds(BossBounds bounds)
        {
            bossBounds = bounds;
            Context.BossBounds = bounds;
        }

        public bool TrySelectAttack(out AttackInstance selected)
        {
            selected = null;
            if (IsAttacking) return false;
            if (Context.ApproachRetreat.Active || Context.MoveWindup.HoldsAttacks) return false;
            
            if (Time.time < aggroAttackBlockUntil) return false;
            if (waitingInQueue) return false;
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

        public bool TryGetAttackInstance(EnemyAttackSO attackSO, out AttackInstance instance)
        {
            instance = null;
            if (IsAttacking || attackSO == null)
                return false;

            foreach (AttackInstance attack in attacks)
            {
                if (attack.Attack == attackSO)
                {
                    instance = attack;
                    return true;
                }
            }

            return false;
        }
        
        private void UpdateUnreachableGiveUp()
        {
            if (!canDropAggro || IsBoss)
            {
                unreachableTimer = 0f;
                return;
            }

            bool chaseBlocked = Time.time - Context.LastChaseBlockedTime < 0.2f;
            bool unreachable = Context.TargetVisible && !IsAttacking && !Context.TargetInRange && chaseBlocked;

            if (!unreachable)
            {
                unreachableTimer = 0f;
                return;
            }

            unreachableTimer += Time.deltaTime;

            bool targetBelow = Context.Target != null && transform.position.y - Context.Target.position.y > targetBelowHeight;
            float giveUpDelay = targetBelow ? Mathf.Min(targetBelowGiveUpDelay, unreachableGiveUpDelay) : unreachableGiveUpDelay;
            if (unreachableTimer < giveUpDelay) return;

            DropAggro();
        }

        private void UpdateOutOfRangeTimer()
        {
            bool outOfRange = IsBoss && Context.TargetVisible && Context.Target != null
                              && !IsAttacking && !Context.TargetInRange;

            if (outOfRange)
                outOfRangeTimer += Time.deltaTime;
            else
                outOfRangeTimer = 0f;
        }

        private void DropAggro()
        {
            Context.ApproachRetreat.Finish();
            unreachableTimer = 0f;
            reaggroCooldownTimer = reaggroCooldown;

            Context.Target = null;
            Context.TargetVisible = false;
            Context.TimeSinceTargetSeen = 0f;
            Context.LastChaseBlockedTime = float.NegativeInfinity;
            Context.TargetInRange = false;

            EnemyCombatTracker.EnemyStoppedTargeting(this);
            wasTargetingPlayer = false;
        }

        private bool IsFacingLocked()
        {
            if (IsAttacking || Time.time < facingLockedUntil) return true;
            if (animator == null || facingLockStates == null || facingLockStates.Length == 0) return false;

            AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
            if (IsFacingLockState(current) && current.normalizedTime < 1f) return true;

            if (animator.IsInTransition(0))
            {
                AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
                if (IsFacingLockState(current) || IsFacingLockState(next)) return true;
            }

            return false;
        }

        private bool IsFacingLockState(AnimatorStateInfo state)
        {
            foreach (string stateName in facingLockStates)
                if (!string.IsNullOrEmpty(stateName) && state.IsName(stateName)) return true;

            return false;
        }

        private void FaceTowards(float targetX)
        {
            float diff = targetX - transform.position.x;
            if (Mathf.Abs(diff) > facingDeadZone)
                Context.FacingRight = diff >= 0f;
        }

        private void ApplyFacing()
        {
            bool flip = Context.FacingRight == spriteFacesLeft;
            transform.localScale = new Vector3(flip ? -1f : 1f, 1f, 1f);
        }

        private Vector3 GetAggroEffectPosition(bool faceTarget = false)
        {
            bool faceRight = transform.lossyScale.x >= 0f;

            if (faceTarget && Context != null && Context.Target != null)
                faceRight = Context.Target.position.x >= transform.position.x;

            float x = Mathf.Abs(transform.lossyScale.x) * aggroEffectOffset.x * (faceRight ? 1f : -1f);
            float y = transform.lossyScale.y * aggroEffectOffset.y;
            return transform.position + new Vector3(x, y, 0f);
        }

        private void LateUpdate()
        {
            UpdateOverlapSorting();
            UpdateAggroEffectFollow();
        }

        private void UpdateAggroEffectFollow()
        {
            if (aggroEffect == null) return;

            if (!aggroEffectFollowsEnemy || !aggroEffect.gameObject.activeInHierarchy || Time.time >= aggroAttackBlockUntil + 1f)
            {
                aggroEffect = null;
                return;
            }

            aggroEffect.transform.position = GetAggroEffectPosition();
        }

        private void SetupOverlapSorting()
        {
            if (spriteRenderer == null) return;

            if (sortingGroup == null)
            {
                sortingGroup = GetComponent<SortingGroup>();
                if (sortingGroup == null)
                {
                    sortingGroup = gameObject.AddComponent<SortingGroup>();
                    sortingGroup.sortingLayerID = spriteRenderer.sortingLayerID;
                    sortingGroup.sortingOrder = spriteRenderer.sortingOrder;
                }
                baseSortingOrder = sortingGroup.sortingOrder;
            }

            if (!inSortedEnemies) { sortedEnemies.Add(this); inSortedEnemies = true; }
        }

        private void UpdateOverlapSorting()
        {
            if (!raiseSortingWhenOverlapping || sortingGroup == null || spriteRenderer == null) return;
            if (IsIdleAndFar()) return;

            Bounds bounds = spriteRenderer.bounds;
            bounds.Expand(overlapPadding * 2f);
            int rank = 0;

            for (int i = 0; i < sortedEnemies.Count; i++)
            {
                Enemy other = sortedEnemies[i];
                if (other == null || other == this || other.spriteRenderer == null || other.sortingGroup == null) continue;
                if (other.sortingGroup.sortingLayerID != sortingGroup.sortingLayerID) continue;
                if (other.baseSortingOrder != baseSortingOrder) continue;
                if (!other.spriteRenderer.enabled || !bounds.Intersects(other.spriteRenderer.bounds)) continue;
                if (WinsSortingAgainst(other)) rank++;
            }

            int order = baseSortingOrder + rank;
            if (sortingGroup.sortingOrder != order) sortingGroup.sortingOrder = order;
        }

        private bool WinsSortingAgainst(Enemy other)
        {
            if (IsAttacking != other.IsAttacking) return IsAttacking;
            return GetInstanceID() > other.GetInstanceID();
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 point = GetAggroEffectPosition();
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(point, 0.15f);
            Gizmos.DrawLine(point + Vector3.left * 0.25f, point + Vector3.right * 0.25f);
            Gizmos.DrawLine(point + Vector3.down * 0.25f, point + Vector3.up * 0.25f);
        }

        public void MarkAttackStarted()
        {
            Context.ApproachRetreat.Finish();
            Context.AttackEvents?.CloseBonusWindow();

            if (Context.Target != null)
                FaceTowards(Context.Target.position.x);
            ApplyFacing();

            IsAttacking = true;
            TakeAttackSlot();
            Context.IsAttacking = true;
            Context.Body.linearVelocity = Vector2.zero;
            attackStartedTime = Time.time;
            attacksSinceLastTeleport++;
        }

        public void FaceDirection(int direction)
        {
            if (direction == 0) return;
            Context.FacingRight = direction > 0;
            ApplyFacing();
        }

        public void FaceCurrentTarget()
        {
            if (Context.Target != null) FaceTowards(Context.Target.position.x);
            ApplyFacing();
        }

        public void KeepAttackAlive() => attackStartedTime = Time.time;

        public void MarkAttackEnded()
        {
            bool wasAttacking = IsAttacking;
            IsAttacking = false;
            ReleaseAttackSlot(wasAttacking);
            if (wasAttacking && queueAttackers) queueYieldUntil = Time.time + queueYieldTime;
            Context.AttackEvents?.CloseBonusWindow();
            Context.IsAttacking = false;
            attackCooldownTimer = Mathf.Max(attackCooldown, attackCooldownTimer);
            if (wasAttacking) facingLockedUntil = Time.time + facingLockAfterAttack;
        }

        public void MarkTeleportUsed()
        {
            attacksSinceLastTeleport = 0;
            damageSinceTeleport = 0;
            teleportCooldownTimer = teleportMinCooldown;
            outOfRangeTimer = 0f;
            Context.ForceTeleportNearTarget = false;
        }

        private EventReference GetHitEvent(DamageInfo info)
        {
            if (info.IsBonus && !vulnerableHitEvent.IsNull) return vulnerableHitEvent;
            if (info.Blocked > 0 && !blockedHitEvent.IsNull) return blockedHitEvent;
            return hitEvent;
        }

        private void OnDamaged(DamageInfo info)
        {
            if (canTeleport && IsBoss) damageSinceTeleport += info.Amount;

            bool isDot = info.DamageType == EDamageType.Dot;
            // Debug.Log($"Enemy blud was damaged for {info.Amount} ({info.DamageType}{crit}{roll}). Current Health: {Context.Health.CurrentHealth}");

            AudioManager.PlaySFXAttached(GetHitEvent(info), gameObject);

            if (hitFlash != null)
            {
                if (info.Blocked > 0) hitFlash.Flash(blockedFlashColor, HitFlash.FlashMode.Edge);
                else hitFlash.Flash(flashColor);
            }
            else
            {
                if (flashRoutine != null)
                    StopCoroutine(flashRoutine);
                flashRoutine = StartCoroutine(FlashRed());
            }

            if (isDot) return;

            if (Context.Health.CurrentHealth <= 0)
            {
                PSpawner.Spawn("EnemyHit", transform.position);
                return;
            }

            if (isStaggerImmune || (staggerOnlyOnComboFinisher && !info.IsComboFinisher))
            {
                PlayHitReaction();
                PSpawner.Spawn("EnemyHit", transform.position);
                return;
            }

            bool forceAllowsStagger = !Context.IsAttacking
                || Context.CurrentAttackForce != AttackForce.Heavy
                || Context.CurrentAttackForce == AttackForce.Zero;

            if (forceAllowsStagger && staggerImmunityTimer <= 0f)
            {
                animator.SetTrigger("Hurt");
                staggerImmunityTimer = staggerImmunityDuration;
                staggerStunTimer = staggerStunDuration;
                attackCooldownTimer = Mathf.Max(attackCooldownTimer, staggerStunDuration + postStaggerAttackDelay);
                rb2D.linearVelocity = new Vector2(0f, rb2D.linearVelocity.y);
            }
            else
            {
                PlayHitReaction();
            }

            PSpawner.Spawn("EnemyHit", transform.position);
        }

        private void PlayHitReaction()
        {
            if (!playHurtOnHit || animator == null || Context.IsAttacking || IsStaggered) return;
            animator.SetTrigger(hitTrigger);

            if (hitTriggerResetRoutine != null) StopCoroutine(hitTriggerResetRoutine);
            hitTriggerResetRoutine = StartCoroutine(ResetHitTriggerSoon());
        }

        private IEnumerator ResetHitTriggerSoon()
        {
            yield return null;
            yield return null;
            if (animator != null) animator.ResetTrigger(hitTrigger);
            hitTriggerResetRoutine = null;
        }

        private void OnDeath()
        {
            // Debug.Log($"Enemy hath died. Rip {name}");

            lootTable?.SpawnInstance(transform.position, Context.Health != null ? Context.Health.ScalingScene : gameObject.scene);
            
            FreezeForDeathSequence();

            if (hasDeathAnimation && animator != null)
            {
                animator.ResetTrigger(hitTrigger);
                animator.ResetTrigger("Hurt");

                int deathHash = Animator.StringToHash(deathStateName);
                if (animator.HasState(0, deathHash))
                    animator.Play(deathHash, 0, 0f);
                else
                    animator.SetTrigger(deathTrigger);

                StartCoroutine(PlayDeathAnimationThenDeactivate());
            }
            else
            {
                gameObject.SetActive(false);
            }
        }
        
        private IEnumerator PlayDeathAnimationThenDeactivate()
        {
            yield return null;

            float duration = GetDeathClipDuration();
            float elapsed = Time.deltaTime;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
            
            gameObject.SetActive(false);
        }

        private float GetDeathClipDuration()
        {
            AnimatorStateInfo state = animator.IsInTransition(0)
                ? animator.GetNextAnimatorStateInfo(0)
                : animator.GetCurrentAnimatorStateInfo(0);

            if (state.IsName(deathStateName) && state.length > 0f && !float.IsInfinity(state.length))
                return Mathf.Min(state.length, deathAnimationTimeout);

            AnimatorClipInfo[] clips = animator.IsInTransition(0)
                ? animator.GetNextAnimatorClipInfo(0)
                : animator.GetCurrentAnimatorClipInfo(0);

            if (clips.Length > 0 && clips[0].clip != null)
            {
                float speed = Mathf.Abs(animator.speed * state.speed);
                float length = speed > 0.0001f ? clips[0].clip.length / speed : clips[0].clip.length;
                return Mathf.Min(length, deathAnimationTimeout);
            }

            return deathAnimationTimeout;
        }

        private IEnumerator FlashRed()
        {
            spriteRenderer.color = flashColor;

            float t = 0f;
            while (t < flashDuration)
            {
                t += Time.deltaTime;
                spriteRenderer.color = Color.Lerp(flashColor, baseColor, t / flashDuration);
                yield return null;
            }

            spriteRenderer.color = baseColor;
            flashRoutine = null;
        }

        public void TriggerLockOn(Transform target)
        {
            Context.Target = target;
            Context.TargetVisible = true;
            Context.TargetPosition = target.position;
            Context.LastKnownTargetPosition = target.position;
            Context.TimeSinceTargetSeen = 0f;
        }

        public void FreezeForDeathSequence()
        {
            if (behaviorAgent != null)
                behaviorAgent.enabled = false;
            
            if(hasSpecialBossFreeze)
                animator.SetTrigger("Freeze");

            rb2D.linearVelocity = Vector2.zero;
            if (disableCollisionOnDeath) rb2D.simulated = false;
            IsAttacking = false;
            ReleaseAttackSlot(false);
            Context.IsAttacking = false;

            foreach (HitBox hitBox in GetComponentsInChildren<HitBox>())
                hitBox.Disable();

            AttackEvents events = Context.AttackEvents != null ? Context.AttackEvents : GetComponentInChildren<AttackEvents>();
            if (events != null) events.CloseParryWindow();
        }

        public void SetPhase(int phase) => Context.Phase = phase;

        public void FreezeForPhaseTransition()
        {
            if (behaviorAgent != null)
                behaviorAgent.enabled = false;

            rb2D.linearVelocity = Vector2.zero;
            Context.ApproachRetreat.Reset();
            MoveWindup.Reset(Context);
            IsAttacking = false;
            ReleaseAttackSlot(false);
            Context.IsAttacking = false;
            
            foreach (HitBox hitBox in GetComponentsInChildren<HitBox>())
                hitBox.Disable();

            AttackEvents events = Context.AttackEvents != null
                ? Context.AttackEvents
                : GetComponentInChildren<AttackEvents>();

            if (events != null)
                events.CloseParryWindow();
        }
        
        public void ResumeAfterPhaseTransition()
        {
            if (behaviorAgent == null)
            {
                Debug.LogWarning($"Behavior Agent is null on {name}");
                return;
            }

            behaviorAgent.enabled = true;
            behaviorAgent.Restart();
            
            Debug.Log("Restarting Boss BG");
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (attacks == null || attacks.Count == 0) return;

            float sum = attacks.Sum(a => a.Weight);
            if (Mathf.Abs(sum - 100f) > 0.01f)
                Debug.LogWarning($"{name}: attack weights sum to {sum}, expected 100");
        }
#endif
    }
}
