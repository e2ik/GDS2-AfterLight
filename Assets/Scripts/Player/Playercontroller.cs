using System.Collections;
using FMODUnity;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(PlayerInput))]
[RequireComponent(typeof(Player))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 8f;
    [SerializeField] private float jumpForce = 15f;
    [SerializeField] private float tapJumpMultiplier = 0.2f;
    [SerializeField, Min(0.02f)] private float jumpBufferTime = 0.1f;
    [SerializeField, Min(0f)] private float jumpEffectHoldTime = 0.08f;
    [SerializeField, Min(0f)] private float turnEffectHoldTime = 0.08f;
    [SerializeField, Min(0f)] private float turnEffectMinSpeed = 2f;
    [SerializeField, Min(0f)] private float turnEffectCooldown = 0.3f;
    [SerializeField, Min(0f)] private float turnEffectMinDistance = 0.5f;
    [SerializeField] private float acceleration = 8f;
    [SerializeField] private float deceleration = 8f;
    [SerializeField] private float velocityPower = 1.2f;
    [SerializeField, Min(0f)] private float airAccelerationMultiplier = 1.3f;
    [SerializeField, Min(0f)] private float airSpeedMultiplier = 1.2f;
    [SerializeField] private float friction = 0.2f;
    [SerializeField] private float passThroughPlatformDuration = 0.25f;

    [SerializeField] private float verticalDeadzone = 0.3f;
    [SerializeField] private float upIntentThreshold = 0.5f;
    [SerializeField] private float downIntentThreshold = 0.7f;
    public float VerticalInput => verticalInput;
    public bool IsUpIntent => intents.Up;
    public bool IsDownIntent => intents.Down;

    [Header("Gravity Settings")]
    [SerializeField] private float normGravity = 3f;
    [SerializeField] private float jumpGravity = 2.5f;
    [SerializeField] private float fallGravity = 4.5f;
    [SerializeField] private float plungeGravity = 10f;
    [SerializeField, Min(0f)] private float maxFallSpeed = 20f;
    [SerializeField, Min(0f)] private float maxPlungeFallSpeed = 0f;
    [SerializeField] private float coyoteTime = 0.15f;

    [Header("Wall Settings")]
    [SerializeField] private float wallSlideSpeed = 2f;
    [SerializeField] private float wallSlideGracePeriod = 0.5f;
    [SerializeField, Min(0f)] private float wallSlideReleaseGrace = 0.25f;
    [SerializeField] [Range(0f, 1f)] private float wallJumpCounterStrength = 0.25f;
    [SerializeField] [Range(0f, 1f)] private float wallSlideUpwardDampening = 0.5f;
    [SerializeField] private float wallCheckNormalThreshold = 0.5f;
    [SerializeField, Min(0f)] private float airOnlyWallOverlapTolerance = 0.05f;
    [SerializeField] private Vector2 wallJumpForce = new(8f, 16f);
    [SerializeField] private float wallJumpDuration = 0.4f;
    [SerializeField] private float wallJumpBufferTime = 0.2f;
    [SerializeField] private bool wallJumpIgnoresTapCut = true;

    [Header("Step Up Settings")]
    [SerializeField] private float maxStepHeight = 0.3f;
    [SerializeField] private float stepCheckDistance = 0.15f;
    [SerializeField] private float stepSmoothSpeed = 6f;

    [Header("Dash Settings")]
    [SerializeField] private float dashVelocity = 20f;
    [SerializeField] [Range(0.1f, 1f)] private float backDashMultiplier = 0.5f;
    [SerializeField] private float dashDuration = 0.2f;
    [SerializeField] private float dashCoolDown = 0.2f;
    [SerializeField] private float dashSkillEnergyCost = 0.1f;
    [SerializeField] private float neutralDashInvulnExtension = 0.1f;
    [SerializeField] private bool directionalDashInvulnerable = true;
    [SerializeField] private bool preventDashBump = true;
    [SerializeField, Range(0f, 1f)] private float dashFlatGroundNormalY = 0.98f;
    [SerializeField] private float perfectDodgeWindow = 0.1f;

    [Header("Hazard Settings")]
    [SerializeField] private float hazardousKnockbackForce = 12f;
    [SerializeField] private float hazardousStaggerDuration = 0.3f;
    public float BounceDuration => hitResponse != null ? hitResponse.BounceDuration : 0.2f;

    [Header("Edge Climb Settings")]
    [Tooltip("Where the player is placed when the climb starts, relative to the ledge corner (x is mirrored by facing).")]
    [SerializeField] private Vector2 climbStartOffset;
    [Tooltip("Where the player ends up when the climb finishes, relative to the ledge corner (x is mirrored by facing).")]
    [SerializeField] private Vector2 climbEndOffset;
    [SerializeField] private bool climbEndFeetOnLedge = true;
    [SerializeField] private bool useGroundedClimbStartOffset = false;
    [SerializeField] private Vector2 groundedClimbStartOffset;
    [SerializeField] private bool debugClimb = false;
    [SerializeField, Min(0f)] private float climbEndClearance = 0.01f;
    [Tooltip("Safety net: finishes the climb if the Climb animation event hasn't fired after this long (e.g. the animation got interrupted). Set it a little above the climb clip's length.")]
    [SerializeField] private float climbTimeout = 1.5f;
    [Tooltip("Delay after a climb ends or is cancelled before another climb can start.")]
    [SerializeField] private float climbCooldown = 0.1f;
    [SerializeField, Min(0f)] private float dropClimbBlockDuration = 0.5f;

    [Header("Detection Settings")]
    public LayerMask groundLayer;
    [SerializeField] private bool snapToGroundOnStart = true;
    [SerializeField, Min(0f)] private float groundSnapMaxDistance = 10f;
    [SerializeField] private float groundCheckDistance = 0.05f;
    [SerializeField] private float groundCheckNormalThreshold = 0.6f;
    [SerializeField, Min(0f)] private float passThroughInsideTolerance = 0.05f;
    [SerializeField] private float wallCheckDistance = 0.05f;
    [SerializeField] private float edgeMargin = 0.05f;
    [SerializeField] private Collider2D bodyCollider;
    [SerializeField] private bool boundsIgnoreTriggers = false;
    [SerializeField] private bool drawDetectionGizmos = true;

    private PlayerEdgeDetection edgeDetection;
    private PlayerClimb climb;
    private PlayerDash dash;
    private PlayerWallMove wall;
    private PlayerMotor motor;
    private PlayerBrain brain;

    // True while a climbable ledge is beside the player; read-only for other scripts.
    [HideInInspector] public bool onEdge => climb != null && climb.OnEdge;

    private bool isStaggered => hitResponse.IsStaggered;
    private bool isBouncing => hitResponse.IsBouncing;
    private bool gravityZeroLockActive;
    private bool isHealing;
    internal const float InputDeadzone = 0.1f;

    private readonly PlayerIntents intents = new PlayerIntents();

    private float horizontalInput, verticalInput;
    private int movementFreezeCount;

    private PlayerAnimation playerAnimation;
    private PlayerCombatController combat;
    private PlayerHeals heals;
    private PlayerStats stats;
    private PlayerHitResponse hitResponse;
    private PlayerPhysicsChecks physicsChecks;
    private Rigidbody2D rb;
    private Collider2D[] playerColliders;
    private Collider2D[] boundsColliders;
    private InventoryDisplay inventoryDisplay;

    public bool InputEnabled { get; set; } = true;
    public bool IsScriptedWalking => brain != null && brain.IsScriptedWalking;
    public int FacingDirection { get; private set; } = 1;
    public bool IsMovementFrozen => movementFreezeCount > 0;
    public bool IsUILocked
    {
        get { return Services.TryGet(out IUIService ui) && ui.IsInputLocked; }
    }
    public bool IsGrounded => motor != null && motor.IsGrounded;
    public bool IsOnDropPlatform => motor != null && motor.IsOnDropPlatform;
    public bool IsWallSliding => wall != null && wall.IsWallSliding;
    private bool isWallSliding => wall != null && wall.IsWallSliding;
    private bool isWallJumping => wall != null && wall.IsWallJumping;
    public bool IsDashing => dash != null && dash.IsDashing;
    public bool IsDashLocked => dash != null && dash.IsDashLocked;
    public bool IsDirectionalDash => dash != null && dash.IsDirectionalDash;
    public bool IsStaggered => isStaggered;
    public bool IsBouncing => isBouncing;
    public bool IsNeutralDash => dash != null && dash.IsNeutralDash;
    public bool IsInPerfectDodgeWindow => dash != null && dash.IsInPerfectDodgeWindow;
    public bool IsNeutralDashInvulnerable => dash != null && dash.IsNeutralDashInvulnerable;
    public bool IsDirectionalDashInvulnerable => dash != null && dash.IsDirectionalDashInvulnerable;
    public bool IsInvulnerable => dash != null && dash.IsInvulnerable;
    public bool IsClimbing => climb != null && climb.IsClimbing;
    private bool isClimbing => climb != null && climb.IsClimbing;
    public bool IsHealing => isHealing;
    public Bounds BodyBounds => Application.isPlaying ? (motor != null ? motor.CachedBounds : ComputePlayerBounds()) : ComputePlayerBounds();

    // Lazy so edit-mode reads (inspector BodyBounds, gizmos) work before Awake has run.
    internal PlayerPhysicsChecks PhysicsChecks => physicsChecks ??= new PlayerPhysicsChecks(transform);

    // Internal surface for the motor / brain / cluster objects.
    internal Rigidbody2D Body => rb;
    internal Transform Self => transform;
    internal PlayerMotor Motor => motor;
    internal PlayerBrain Brain => brain;
    internal PlayerClimb ClimbObject => climb;
    internal PlayerWallMove Wall => wall;
    internal Collider2D[] PlayerColliders => playerColliders;
    internal Collider2D[] BoundsColliders => boundsColliders;
    internal Collider2D BodyCollider => bodyCollider;
    internal bool BoundsIgnoreTriggers => boundsIgnoreTriggers;
    internal LayerMask GroundLayerField => groundLayer;
    internal bool IsDead => stats != null && stats.IsDead;
    internal bool IsGravityZeroed => gravityZeroLockActive || isClimbing;
    internal float LastMoveHorizontal => lastMoveHorizontal;
    internal float LastJumpTime => brain != null ? brain.LastJumpTime : float.NegativeInfinity;
    internal bool IsWallJumping => isWallJumping;
    internal Vector2 LastHitPoint => motor != null ? motor.LastHitPoint : Vector2.zero;
    internal Collider2D RawGroundCollider => motor != null ? motor.RawGroundCollider : null;
    internal Vector2 CurrentSurfaceNormal => motor != null ? motor.CurrentSurfaceNormal : Vector2.up;
    internal void SetSurfaceProbe(Vector2 normal, Vector2 point) => motor?.SetSurfaceProbe(normal, point);
    internal void SetSurfaceNormal(Vector2 normal) => motor?.SetSurfaceNormal(normal);
    internal Bounds CachedBounds => motor != null ? motor.CachedBounds : ComputePlayerBounds();
    internal Vector2 LastGroundedPos => motor != null ? motor.LastGroundedPos : Vector2.zero;
    internal float HorizontalInput => horizontalInput;
    internal PlayerCombatController Combat => combat;
    internal PlayerAnimation Animation => playerAnimation;

    internal void SetHorizontalInput(float value) => horizontalInput = value;

    internal void InvokeStopWallJumping(float duration)
    {
        CancelInvoke(nameof(StopWallJumping));
        Invoke(nameof(StopWallJumping), duration);
    }
    internal void CancelStopWallJump() => CancelInvoke(nameof(StopWallJumping));
    internal void InvokeStopDash(float duration)
    {
        CancelInvoke(nameof(StopDashing));
        Invoke(nameof(StopDashing), duration);
    }
    internal void CancelStopDash() => CancelInvoke(nameof(StopDashing));
    internal void InvokeClimbCooldown(float duration) => Invoke(nameof(AllowClimb), duration);

    internal void FlipTo(int dir)
    {
        FacingDirection = dir;
        transform.localScale = new Vector3(FacingDirection, transform.localScale.y, transform.localScale.z);
    }

    // The climb takes over from a wall jump or wall slide.
    internal void EndWallJumpTakeover()
    {
        if (wall != null) wall.EndTakeover();
        CancelInvoke(nameof(StopWallJumping));
    }

    internal void TeleportTo(Vector2 position)
    {
        rb.position = position;
        transform.position = position;
    }

    private bool IsSkillBaseLocked =>
        combat.IsSkillPhysicsLocked
        || combat.IsChargeInputHeld;

    public bool IsSkillActive => IsSkillBaseLocked || combat.IsSkilling;
    public bool IsMovementLockedBySkill => IsSkillBaseLocked || combat.IsSkillingWithMovementLock;
    internal bool IsFrozenOrSkillLocked => IsMovementFrozen || IsMovementLockedBySkill || combat.IsPlunging;

    // Was PlayerStateMachine. These three queries were its only live surface.
    public bool IsPerformingAction => combat.IsAttacking || combat.IsSkilling || combat.IsChargeInputHeld || IsDashing;

    public bool IsAttackSuppressed(bool plungeHoldForced) =>
        combat.IsParrying || combat.IsSkilling || combat.IsPlunging || plungeHoldForced;

    public string GetPlungeHoldCancelReason(bool hurtHoldActive)
    {
        if (IsGrounded)
        {
            if (rb != null && rb.linearVelocityY <= 0.01f) return "grounded";
        }
        if (IsDashing) return "dashing";
        if (isWallSliding) return "wall sliding";
        if (isClimbing) return "climbing";
        if (hurtHoldActive) return "hurt";
        if (combat.IsPlunging) return "plunging again";
        if (combat.IsAttacking) return "attacking";
        if (combat.IsSkilling) return "skilling";
        if (combat.IsParrying) return "parrying";
        return null;
    }

    private bool physicsSuspended;
    private float preSuspendGravityScale;
    public bool IsPhysicsSuspended => physicsSuspended;

    private int lastFacingDirection;
    private float lastMoveHorizontal;

    public EventReference dashEvent;

    private void Awake()
    {
        Player player = GetComponent<Player>();
        playerAnimation = player.Animation;
        combat = player.CombatController;
        heals = player.Heals;
        stats = player.Stats;
        hitResponse = GetComponent<PlayerHitResponse>() ?? gameObject.AddComponent<PlayerHitResponse>();
        rb = GetComponent<Rigidbody2D>();
        playerColliders = GetComponentsInChildren<Collider2D>(true);
        edgeDetection = GetComponentInChildren<PlayerEdgeDetection>(true);

        motor = new PlayerMotor(this);
        motor.GroundCheckDistance = groundCheckDistance;
        motor.GroundCheckNormalThreshold = groundCheckNormalThreshold;
        motor.EdgeMargin = edgeMargin;
        motor.PassThroughInsideTolerance = passThroughInsideTolerance;
        motor.PassThroughPlatformDuration = passThroughPlatformDuration;
        motor.DropClimbBlockDuration = dropClimbBlockDuration;
        motor.NormGravity = normGravity;
        motor.JumpGravity = jumpGravity;
        motor.FallGravity = fallGravity;
        motor.PlungeGravity = plungeGravity;
        motor.MaxFallSpeed = maxFallSpeed;
        motor.MaxPlungeFallSpeed = maxPlungeFallSpeed;
        motor.GroundSnapMaxDistance = groundSnapMaxDistance;
        boundsColliders = motor.BuildBoundsColliders();

        brain = new PlayerBrain(this);
        brain.Intents = intents;
        brain.MoveSpeed = moveSpeed;
        brain.JumpForce = jumpForce;
        brain.TapJumpMultiplier = tapJumpMultiplier;
        brain.JumpBufferTime = jumpBufferTime;
        brain.JumpEffectHoldTime = jumpEffectHoldTime;
        brain.TurnEffectHoldTime = turnEffectHoldTime;
        brain.TurnEffectMinSpeed = turnEffectMinSpeed;
        brain.TurnEffectCooldown = turnEffectCooldown;
        brain.TurnEffectMinDistance = turnEffectMinDistance;
        brain.Acceleration = acceleration;
        brain.Deceleration = deceleration;
        brain.VelocityPower = velocityPower;
        brain.AirAccelerationMultiplier = airAccelerationMultiplier;
        brain.AirSpeedMultiplier = airSpeedMultiplier;
        brain.Friction = friction;
        brain.CoyoteTime = coyoteTime;
        brain.WallJumpCounterStrength = wallJumpCounterStrength;
        brain.MaxStepHeight = maxStepHeight;
        brain.StepCheckDistance = stepCheckDistance;
        brain.StepSmoothSpeed = stepSmoothSpeed;

        climb = new PlayerClimb(this, edgeDetection);
        climb.ClimbStartOffset = climbStartOffset;
        climb.ClimbEndOffset = climbEndOffset;
        climb.ClimbEndFeetOnLedge = climbEndFeetOnLedge;
        climb.UseGroundedClimbStartOffset = useGroundedClimbStartOffset;
        climb.GroundedClimbStartOffset = groundedClimbStartOffset;
        climb.DebugClimb = debugClimb;
        climb.ClimbEndClearance = climbEndClearance;
        climb.ClimbTimeout = climbTimeout;
        climb.ClimbCooldown = climbCooldown;
        brain.Climb = climb;

        dash = new PlayerDash(this);
        dash.Intents = intents;
        dash.DashVelocity = dashVelocity;
        dash.BackDashMultiplier = backDashMultiplier;
        dash.DashDuration = dashDuration;
        dash.DashCoolDown = dashCoolDown;
        dash.DashSkillEnergyCost = dashSkillEnergyCost;
        dash.NeutralDashInvulnExtension = neutralDashInvulnExtension;
        dash.DirectionalDashInvulnerable = directionalDashInvulnerable;
        dash.PreventDashBumpFlag = preventDashBump;
        dash.DashFlatGroundNormalY = dashFlatGroundNormalY;
        dash.PerfectDodgeWindow = perfectDodgeWindow;
        dash.DashEvent = dashEvent;
        brain.Dash = dash;

        wall = new PlayerWallMove(this);
        wall.Intents = intents;
        wall.WallSlideSpeed = wallSlideSpeed;
        wall.WallSlideGracePeriod = wallSlideGracePeriod;
        wall.WallSlideReleaseGrace = wallSlideReleaseGrace;
        wall.WallSlideUpwardDampening = wallSlideUpwardDampening;
        wall.WallCheckNormalThreshold = wallCheckNormalThreshold;
        wall.AirOnlyWallOverlapTolerance = airOnlyWallOverlapTolerance;
        wall.WallJumpForce = wallJumpForce;
        wall.WallJumpDuration = wallJumpDuration;
        wall.WallJumpBufferTime = wallJumpBufferTime;
        wall.WallJumpIgnoresTapCut = wallJumpIgnoresTapCut;
        wall.WallCheckDistance = wallCheckDistance;
        wall.CoyoteTime = coyoteTime;
        brain.Wall = wall;
    }

    private void Start()
    {
        rb.gravityScale = normGravity;
        lastFacingDirection = FacingDirection;

        if (snapToGroundOnStart) SnapToGround();
    }

    public bool SnapToGround(float maxDistance = -1f)
    {
        if (rb == null) return false;

        bool restoreDisabledColliders = physicsSuspended;
        if (restoreDisabledColliders) SetCollidersEnabled(true);

        try
        {
            return motor.SnapToGroundInternal(maxDistance);
        }
        finally
        {
            if (restoreDisabledColliders) SetCollidersEnabled(false);
        }
    }

    private void Update()
    {
        if (dash != null) dash.TickInvulnerability(Time.deltaTime);

        if (!IsUILocked && CanMove()) brain.Flip();
        brain.UpdatePendingTurnEffect();
        if (InputEnabled && !IsMovementFrozen)
        {
            PerformInventoryAction();
            HandleHeal();
        }
        else
        {
            intents.Inventory = false;
            intents.Heal = false;
        }

        if (!InputEnabled)
        {
            intents.ConsumeJump();
            intents.ConsumeDash();
        }
    }

    private void FixedUpdate()
    {
        if (physicsSuspended) return;

        if (motor.StepPre())
        {
            motor.DeathStep();
            return;
        }

        brain.PreStep();
        motor.Sense();
        brain.Step();
        motor.PostStep();
    }

    public void FreezeMovement(bool freeze)
    {
        movementFreezeCount = freeze ? movementFreezeCount + 1 : Mathf.Max(0, movementFreezeCount - 1);

        if (freeze)
        {
            if (IsDashing && !IsDashLocked)
            {
                CancelInvoke(nameof(StopDashing));
                StopDashing();
            }

            rb.linearVelocity = new Vector2(0f, rb.linearVelocityY);
            intents.ConsumeJump();
            intents.ConsumeDash();
        }
        else if (movementFreezeCount == 0)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocityY);
            intents.ConsumeJump();
            intents.ConsumeDash();
        }
    }

    public void SetPhysicsSuspended(bool suspend)
    {
        if (suspend == physicsSuspended) return;
        physicsSuspended = suspend;

        SetCollidersEnabled(!suspend);

        if (suspend)
        {
            CancelClimb();
            preSuspendGravityScale = rb.gravityScale;
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            rb.gravityScale = 0f;
        }
        else
        {
            rb.gravityScale = preSuspendGravityScale;
        }
    }

    public void SetCollidersEnabled(bool enabledState)
    {
        if (playerColliders == null || playerColliders.Length == 0)
            playerColliders = GetComponentsInChildren<Collider2D>(true);

        foreach (var col in playerColliders)
        {
            if (col != null) col.enabled = enabledState;
        }
    }

    // Generic gravity override, driven by combat for skill charge/execution states.
    public void SetGravityZeroLock(bool active)
    {
        if (gravityZeroLockActive == active) return;
        gravityZeroLockActive = active;
        if (active)
        {
            rb.linearVelocity = Vector2.zero;
            rb.gravityScale = 0f;
            if (wall != null) wall.EndSlide();
        }
        else
        {
            motor.PostStep();
        }
    }

    public bool CanMove() => (InputEnabled || IsScriptedWalking)
                             && !IsMovementFrozen
                             && !isWallJumping
                             && !IsDashing
                             && !isStaggered
                             && !isWallSliding
                             && !IsMovementLockedBySkill
                             && !combat.IsPlunging
                             && !isClimbing
                             && !isHealing;

    public bool IsWallSlideBlocked => wall != null && wall.IsWallSlideBlocked;
    public Collider2D GroundCollider => IsGrounded ? motor.GroundCollider : null;

    public void BlockWallSlide(float duration) => wall?.BlockWallSlide(duration);

    private void StopWallJumping() => wall?.StopWallJumping();

    public bool ForceNeutralDash() => dash != null && dash.ForceNeutral();

    public void SetDashLockedDuringAttack(bool locked) => dash?.SetLocked(locked);

    public void CancelDash() => dash?.Cancel();

    internal void StopDashing() => dash?.Stop();

    private void AllowClimb() => climb?.AllowClimb();

    private void Climb() => climb?.Finish(); //triggered in animation events

    // Stops a climb part-way (knockback, bounce, physics suspended) without moving the player.
    public void CancelClimb() => climb?.Cancel();

    public void ResetPosition()
    {
        if(Services.Get<IFadeService>().IsAvailable)
            StartCoroutine(ResetPosCoroutine());
        else
            transform.position = LastGroundedPos;
    }

    [SerializeField] private float fadeDuration = 0.1f;
    private IEnumerator ResetPosCoroutine()
    {
        FreezeMovement(true);
        Services.Get<IFadeService>().FadeOut(fadeDuration);
        yield return new WaitForSeconds(fadeDuration * 4);
        transform.position = LastGroundedPos;
        FreezeMovement(false);
        yield return new WaitForSeconds(fadeDuration);
        Services.Get<IFadeService>().FadeIn(fadeDuration);
    }

    private Coroutine attemptHealRoutine;
    public event System.Action OnHealStarted;
    public event System.Action OnHealDenied;

    private void HandleHeal()
    {
        if (!intents.Heal) return;
        intents.Heal = false;

        if (isHealing) return;

        if (heals != null && heals.GetCurrentHealCount() <= 0)
        {
            OnHealDenied?.Invoke();
            return;
        }

        if (!CanMove() || !combat.CanHeal || heals == null || (stats != null && stats.CurrentHealth >= stats.MaxHealth)) return;

        isHealing = true;
        rb.linearVelocityX = 0;
        OnHealStarted?.Invoke();
        Tutorial.TutorialEvents.Raise(Tutorial.TutorialEvents.PlayerHealed);
    }

    public void CancelHeal()
    {
        isHealing = false;
    }
    public void FinishHealing() //animation event
    {
        if (!isHealing) return;
        heals.TryUseHeal();
        isHealing = false;
        if (playerAnimation != null) playerAnimation.FlashOnHeal();
    }

    #region Damage & Stagger (forwarding to PlayerHitResponse)

    public void ApplyKnockback(Vector2 sourcePosition, AttackForce attackForce, bool applyStagger = true, bool playHurtAnimation = true)
        => hitResponse.ApplyKnockback(sourcePosition, attackForce, applyStagger, playHurtAnimation);

    public void ApplyKnockback(Vector2 sourcePosition, float force, float staggerDuration, bool applyStagger = true, bool playHurtAnimation = true, Vector2? directionOverride = null)
        => hitResponse.ApplyKnockback(sourcePosition, force, staggerDuration, applyStagger, playHurtAnimation, directionOverride);

    public void ApplyBounceImpulse(Vector2 sourcePosition, float force)
        => hitResponse.ApplyBounceImpulse(sourcePosition, force);

    public void ApplyBounceImpulseInDirection(Vector2 direction, float force)
        => hitResponse.ApplyBounceImpulseInDirection(direction, force);

    public void TriggerBounce(Vector2 sourcePosition, float force, float duration)
        => hitResponse.TriggerBounce(sourcePosition, force, duration);

    public void PlayBounceState(float duration)
        => hitResponse.PlayBounceState(duration);

    #endregion

    #region Input Callbacks

    public void OnMove(InputValue value)
    {
        Vector2 raw = value.Get<Vector2>();

        verticalInput = Mathf.Abs(raw.y) > verticalDeadzone ? raw.y : 0f;

        bool verticalDominant = Mathf.Abs(raw.y) > Mathf.Abs(raw.x);
        intents.Up = raw.y > upIntentThreshold && verticalDominant;
        intents.Down = raw.y < -downIntentThreshold && verticalDominant;
        intents.Move = raw;

        lastMoveHorizontal = Mathf.Abs(raw.x) > InputDeadzone
            ? Mathf.Sign(raw.x) * Mathf.Clamp01(raw.magnitude)
            : 0f;

        if (!IsScriptedWalking) horizontalInput = lastMoveHorizontal;
    }

    public void StartScriptedWalk(float targetX, System.Action onArrived = null, float speedMultiplier = 1f, float timeout = 3f)
        => brain.StartScriptedWalk(targetX, onArrived, speedMultiplier, timeout);

    public void CancelScriptedWalk() => brain.CancelScriptedWalk();

    public void OnJump(InputValue value)
    {
        if (value.isPressed && (IsUILocked || !InputEnabled)) return;

        if (value.isPressed)
        {
            combat.CancelParry();
            intents.JumpPressed = true;
            intents.JumpReleased = false;
            intents.JumpHeld = true;
            brain.SetJumpHeld(true);
            brain.QueueJumpBuffer();
        }
        else
        {
            intents.JumpReleased = true;
            intents.JumpHeld = false;
            brain.SetJumpHeld(false);
        }
    }

    public void OnDash(InputValue value)
    {
        if (value.isPressed && (IsUILocked || !InputEnabled)) return;

        intents.DashPressed = value.isPressed;
        intents.DashReleased = !value.isPressed;
    }

    public void OnInventory()
    {
        if (!InputEnabled) return;
        intents.Inventory = true;
    }

    private void OnHeal()
    {
        if (!InputEnabled) return;
        intents.Heal = true;
    }

    #endregion

    #region Physics Checks & Utilities

    internal RaycastHit2D RaycastIgnoringSelf(Vector2 origin, Vector2 direction, float distance)
        => PhysicsChecks.RaycastIgnoringSelf(groundLayer, origin, direction, distance);

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (!drawDetectionGizmos || !Application.isPlaying) return;

        Bounds bounds = CachedBounds;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(bounds.center, bounds.size);

        float dir = Mathf.Abs(horizontalInput) > InputDeadzone ? Mathf.Sign(horizontalInput) : FacingDirection;
        float rayLen = bounds.extents.x + wallCheckDistance;

        Vector2 head = new(bounds.center.x, bounds.max.y - (bounds.size.y * 0.1f));
        Vector2 chest = new(bounds.center.x, bounds.center.y + (bounds.extents.y * 0.2f));
        Vector2 waist = new(bounds.center.x, bounds.min.y + (bounds.size.y * 0.3f));

        DrawWallRayGizmo(head, dir, rayLen);
        DrawWallRayGizmo(chest, dir, rayLen);
        DrawWallRayGizmo(waist, dir, rayLen);
    }

    private void DrawWallRayGizmo(Vector2 origin, float dir, float len)
    {
        RaycastHit2D hit = PhysicsChecks.RaycastIgnoringSelf(groundLayer, origin, Vector2.right * dir, len);
        bool valid = hit.collider != null && Mathf.Abs(hit.normal.x) > wallCheckNormalThreshold;

        Gizmos.color = valid ? Color.green : (hit.collider != null ? new Color(1f, 0.5f, 0f) : Color.red);
        Vector2 end = hit.collider != null ? hit.point : origin + Vector2.right * dir * len;
        Gizmos.DrawLine(origin, end);
        Gizmos.DrawWireSphere(end, 0.03f);
    }
#endif

    public bool IsAboutToLand(out RaycastHit2D hitInfo, float lookAheadDistance = 0.5f)
    {
        if (motor == null) { hitInfo = default; return false; }
        return motor.IsAboutToLand(out hitInfo, lookAheadDistance);
    }

    private Bounds ComputePlayerBounds()
        => motor != null ? motor.ComputePlayerBounds() : PhysicsChecks.ComputeBounds(boundsColliders, transform.position);

    private void PerformInventoryAction()
    {
        if (!intents.Inventory) return;
        intents.Inventory = false;

        if (inventoryDisplay == null)
            inventoryDisplay = UnityEngine.Object.FindFirstObjectByType<InventoryDisplay>(FindObjectsInactive.Include);

        if (inventoryDisplay != null && GameUI.UIGlobalInput.Instance != null)
        {
            bool anyPanelOpen = Services.TryGet(out IUIService ui) && ui.HasOpenWindows;
            if (anyPanelOpen && InputManager.IsUsingGamepad) return;
            GameUI.UIGlobalInput.Instance.ToggleWindow(inventoryDisplay);
        }
    }

    public void ApplyHazardKnockback(Vector2 contactPoint) =>
        ApplyHazardKnockback(contactPoint, hazardousKnockbackForce, hazardousStaggerDuration);

    public bool ApplyHazardKnockback(Vector2 contactPoint, float force, float staggerDuration, Vector2? directionOverride = null)
    {
        if (physicsSuspended || isStaggered || isBouncing || IsSkillActive || IsDead) return false;

        bool wasPlunging = combat.WasRecentlyPlunging;

        CancelClimb();
        CancelHeal();
        combat.ForceCancelAttack();
        if (IsDashing) CancelDash();

        float backX = Mathf.Abs(rb.linearVelocityX) > 0.1f ? -Mathf.Sign(rb.linearVelocityX) : -FacingDirection;
        rb.linearVelocity = Vector2.zero;
        Vector2 dir = directionOverride ?? new Vector2(backX, 1f);
        rb.AddForce(dir.normalized * force, ForceMode2D.Impulse);

        if (wasPlunging) PlayBounceState(BounceDuration);
        else hitResponse.StartHitStagger(staggerDuration);

        return true;
    }

    #endregion
}