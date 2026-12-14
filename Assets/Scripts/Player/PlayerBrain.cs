using UnityEngine;

// Decision layer: owns the movement clusters and turns input flags into motion. Extracted from PlayerController. Tuning stays on the controller.
public class PlayerBrain
{
    private readonly PlayerController owner;
    public PlayerIntents Intents;

    // Tuning, pushed in by the controller.
    public float MoveSpeed { get; set; }
    public float JumpForce { get; set; }
    public float TapJumpMultiplier { get; set; }
    public float JumpBufferTime { get; set; }
    public float JumpEffectHoldTime { get; set; }
    public float TurnEffectHoldTime { get; set; }
    public float TurnEffectMinSpeed { get; set; }
    public float TurnEffectCooldown { get; set; }
    public float TurnEffectMinDistance { get; set; }
    public float Acceleration { get; set; }
    public float Deceleration { get; set; }
    public float VelocityPower { get; set; }
    public float AirAccelerationMultiplier { get; set; }
    public float AirSpeedMultiplier { get; set; }
    public float Friction { get; set; }
    public float CoyoteTime { get; set; }
    public float WallJumpCounterStrength { get; set; }
    public float MaxStepHeight { get; set; }
    public float StepCheckDistance { get; set; }
    public float StepSmoothSpeed { get; set; }

    public PlayerClimb Climb { get; internal set; }
    public PlayerDash Dash { get; internal set; }
    public PlayerWallMove Wall { get; internal set; }

    public bool IsScriptedWalking => scriptedWalkActive;
    public float LastJumpTime => lastJumpTime;

    private float jumpBufferTimer;
    private float coyoteTimeCounter;
    private float lastJumpTime = float.NegativeInfinity;
    private bool jumpHeld;

    private bool jumpEffectPending;
    private float jumpEffectTimer;
    private Vector2 jumpEffectPosition;
    private Vector2 jumpEffectNormal;

    private bool turnEffectPending;
    private float turnEffectTimer;
    private int turnEffectDirection;
    private float lastTurnEffectTime = float.NegativeInfinity;
    private float lastTurnEffectX = float.PositiveInfinity;

    private bool scriptedWalkActive;
    private float scriptedWalkTargetX;
    private float scriptedWalkSpeed;
    private float scriptedWalkTimer;
    private bool scriptedWalkRestoreInput;
    private System.Action scriptedWalkArrived;

    public PlayerBrain(PlayerController owner)
    {
        this.owner = owner;
    }

    // Jump buffer + queued jump effect, the head of FixedUpdate after the death branch.
    public void PreStep()
    {
        if (Intents.JumpPressed)
        {
            jumpBufferTimer -= Time.fixedDeltaTime;
            if (jumpBufferTimer < 0f) Intents.ConsumeJumpPressed();
        }

        UpdatePendingJumpEffect();
    }

    public void QueueJumpBuffer() => jumpBufferTimer = JumpBufferTime;

    // The decision sequence of FixedUpdate, in the original order.
    public void Step()
    {
        Climb?.Handle();
        HandleStepUp();
        UpdateScriptedWalk();
        HandleMovement();
        Wall?.Slide();
        HandleJump();
        Wall?.Jump();
        Dash?.Handle();
        Dash?.PreventBump();
        HandlePlunge();
    }

    private void HandleMovement()
    {
        Rigidbody2D rb = owner.Body;
        float horizontalInput = owner.HorizontalInput;

        if (owner.IsMovementFrozen && !owner.IsClimbing)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocityY);
            return;
        }

        if (owner.IsMovementLockedBySkill || owner.IsStaggered || owner.IsClimbing) return;

        bool duringWallJump = owner.IsWallJumping && Mathf.Abs(horizontalInput) > PlayerController.InputDeadzone;
        if (!owner.CanMove() && !duringWallJump) return;

        float targetSpeed = horizontalInput * MoveSpeed;
        if (!owner.IsGrounded) targetSpeed *= AirSpeedMultiplier;
        float speedDif = targetSpeed - rb.linearVelocityX;
        bool accelerating = Mathf.Abs(horizontalInput) > PlayerController.InputDeadzone;
        float accelRate = accelerating ? Acceleration : Deceleration;
        if (accelerating && !owner.IsGrounded) accelRate *= AirAccelerationMultiplier;
        float movement = Mathf.Pow(Mathf.Abs(speedDif) * accelRate, VelocityPower) * Mathf.Sign(speedDif);

        if (owner.IsWallJumping && horizontalInput != 0f && Mathf.Sign(horizontalInput) != Mathf.Sign(Wall.WallJumpDirection))
            movement *= WallJumpCounterStrength;

        rb.AddForce(movement * Vector2.right);

        if (owner.IsGrounded && Mathf.Abs(horizontalInput) < PlayerController.InputDeadzone)
        {
            float f = Mathf.Min(Mathf.Abs(rb.linearVelocityX), Friction) * Mathf.Sign(rb.linearVelocityX);
            rb.AddForce(Vector2.right * -f, ForceMode2D.Impulse);
        }
    }

    private void HandleStepUp()
    {
        if (!owner.IsGrounded) return;
        if (owner.IsMovementFrozen || owner.IsMovementLockedBySkill || owner.IsStaggered || owner.IsWallSliding || owner.IsDashing || owner.IsClimbing) return;
        if (Mathf.Abs(owner.HorizontalInput) < PlayerController.InputDeadzone) return;

        Bounds bounds = owner.CachedBounds;
        float dir = Mathf.Sign(owner.HorizontalInput);

        Vector2 lowOrigin = new(bounds.center.x + dir * bounds.extents.x, bounds.min.y + 0.05f);
        RaycastHit2D lowHit = owner.RaycastIgnoringSelf(lowOrigin, Vector2.right * dir, StepCheckDistance);
        if (lowHit.collider == null) return;

        Vector2 highOrigin = new(lowOrigin.x, bounds.min.y + MaxStepHeight);
        RaycastHit2D highHit = owner.RaycastIgnoringSelf(highOrigin, Vector2.right * dir, StepCheckDistance);
        if (highHit.collider != null) return;

        owner.Body.position += new Vector2(0f, StepSmoothSpeed * Time.fixedDeltaTime);
    }

    private void HandleJump()
    {
        Rigidbody2D rb = owner.Body;
        bool canJump = owner.InputEnabled
                       && !owner.IsMovementFrozen
                       && !owner.IsWallJumping
                       && !owner.IsStaggered
                       && !owner.IsWallSliding
                       && !owner.IsMovementLockedBySkill
                       && !owner.Combat.IsPlunging
                       && !owner.IsClimbing
                       && !owner.IsHealing;
        if (!canJump) return;

        coyoteTimeCounter = owner.IsGrounded ? CoyoteTime : coyoteTimeCounter - Time.fixedDeltaTime;

        if (Intents.JumpPressed && coyoteTimeCounter > 0f)
        {
            if (owner.VerticalInput < -0.5f && owner.Motor.TryPassThroughPlatform())
            {
                Tutorial.TutorialEvents.Raise(Tutorial.TutorialEvents.PlayerDroppedThrough);
                Intents.ConsumeJump();
                return;
            }

            if (owner.IsDashing)
            {
                owner.CancelInvoke(nameof(owner.StopDashing));
                owner.StopDashing();
            }

            owner.Combat.ForceCancelAttack();
            owner.Combat.NotifyJumpInputReceived();

            if (!owner.IsGrounded || rb.linearVelocityY < 0f) rb.linearVelocityY = 0f;
            rb.AddForce(Vector2.up * JumpForce, ForceMode2D.Impulse);
            lastJumpTime = Time.fixedTime;

            QueueJumpEffect();
            Tutorial.TutorialEvents.Raise(Tutorial.TutorialEvents.PlayerJumped);

            Intents.ConsumeJump();
            coyoteTimeCounter = 0f;
        }

        if (Intents.JumpReleased)
        {
            if (rb.linearVelocityY > 0)
                rb.AddForce(Vector2.down * (rb.linearVelocityY * (1f - TapJumpMultiplier)), ForceMode2D.Impulse);
            Intents.ReleaseJumpCut();
        }
    }

    private void HandlePlunge()
    {
        Rigidbody2D rb = owner.Body;
        if (!owner.Combat.IsPlunging || owner.IsBouncing || owner.IsStaggered || owner.IsClimbing) return;
        if (rb.linearVelocityY > 0.1f) rb.linearVelocityY = 0f;
        rb.linearVelocityX = 0;
    }

    public void Flip()
    {
        if (Mathf.Abs(owner.HorizontalInput) > PlayerController.InputDeadzone)
        {
            int newFacingDirection = owner.HorizontalInput > 0f ? 1 : -1;

            if (newFacingDirection != owner.FacingDirection)
            {
                owner.FlipTo(newFacingDirection);

                if (owner.IsGrounded)
                    QueueTurnEffect();
            }
        }
    }

    private void QueueJumpEffect()
    {
        if (!jumpHeld) return;

        Bounds bounds = owner.CachedBounds;
        jumpEffectPosition = new Vector2(bounds.center.x, bounds.min.y);
        jumpEffectNormal = owner.Motor.CurrentSurfaceNormal;
        jumpEffectTimer = JumpEffectHoldTime;
        jumpEffectPending = true;

        if (JumpEffectHoldTime <= 0f) UpdatePendingJumpEffect();
    }

    private void UpdatePendingJumpEffect()
    {
        if (!jumpEffectPending) return;

        if (!jumpHeld)
        {
            jumpEffectPending = false;
            return;
        }

        jumpEffectTimer -= Time.fixedDeltaTime;
        if (jumpEffectTimer > 0f) return;

        jumpEffectPending = false;
        owner.Animation.TriggerJumpEffectAt(jumpEffectPosition, jumpEffectNormal);
    }

    private void QueueTurnEffect()
    {
        turnEffectPending = false;
        if (Mathf.Abs(owner.Body.linearVelocityX) < TurnEffectMinSpeed) return;

        turnEffectDirection = owner.FacingDirection;
        turnEffectTimer = TurnEffectHoldTime;
        turnEffectPending = true;

        if (TurnEffectHoldTime <= 0f) UpdatePendingTurnEffect();
    }

    public void UpdatePendingTurnEffect()
    {
        if (!turnEffectPending) return;

        bool stillTurned = owner.FacingDirection == turnEffectDirection
                           && owner.IsGrounded
                           && Mathf.Abs(owner.HorizontalInput) > PlayerController.InputDeadzone;
        if (!stillTurned)
        {
            turnEffectPending = false;
            return;
        }

        turnEffectTimer -= Time.deltaTime;
        if (turnEffectTimer > 0f) return;

        turnEffectPending = false;

        if (Time.time - lastTurnEffectTime < TurnEffectCooldown) return;
        if (Mathf.Abs(owner.Body.position.x - lastTurnEffectX) < TurnEffectMinDistance) return;

        lastTurnEffectTime = Time.time;
        lastTurnEffectX = owner.Body.position.x;
        owner.Animation.TriggerTurnDustEffect(turnEffectDirection);
    }

    public void SetJumpHeld(bool held) => jumpHeld = held;

    public void StartScriptedWalk(float targetX, System.Action onArrived = null, float speedMultiplier = 1f, float timeout = 3f)
    {
        if (scriptedWalkActive) FinishScriptedWalk(false);

        scriptedWalkActive = true;
        scriptedWalkTargetX = targetX;
        scriptedWalkSpeed = Mathf.Clamp01(speedMultiplier);
        scriptedWalkTimer = timeout;
        scriptedWalkArrived = onArrived;
        scriptedWalkRestoreInput = owner.InputEnabled;

        owner.InputEnabled = false;
        Intents.ConsumeJump();
        Intents.ConsumeDash();
    }

    public void CancelScriptedWalk()
    {
        if (scriptedWalkActive) FinishScriptedWalk(false);
    }

    private void UpdateScriptedWalk()
    {
        if (!scriptedWalkActive) return;

        scriptedWalkTimer -= Time.fixedDeltaTime;
        float dx = scriptedWalkTargetX - owner.Body.position.x;

        if (Mathf.Abs(dx) <= 0.1f || scriptedWalkTimer <= 0f)
        {
            FinishScriptedWalk(true);
            return;
        }

        owner.SetHorizontalInput(Mathf.Sign(dx) * scriptedWalkSpeed);
    }

    private void FinishScriptedWalk(bool invokeCallback)
    {
        scriptedWalkActive = false;
        owner.SetHorizontalInput(0f);
        owner.Body.linearVelocity = new Vector2(0f, owner.Body.linearVelocityY);

        if (scriptedWalkRestoreInput) owner.InputEnabled = true;
        owner.SetHorizontalInput(owner.InputEnabled ? owner.LastMoveHorizontal : 0f);

        System.Action callback = scriptedWalkArrived;
        scriptedWalkArrived = null;
        if (invokeCallback) callback?.Invoke();
    }
}