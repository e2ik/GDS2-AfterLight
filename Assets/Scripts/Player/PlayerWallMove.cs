using Tutorial;
using UnityEngine;

// Wall slide + wall jump state machine, extracted from PlayerController. Tuning stays on the controller.
public class PlayerWallMove
{
    private readonly PlayerController owner;
    public PlayerIntents Intents;

    // Tuning, pushed in by the controller from its [SerializeField] values.
    public float WallSlideSpeed { get; set; }
    public float WallSlideGracePeriod { get; set; }
    public float WallSlideReleaseGrace { get; set; }
    public float WallSlideUpwardDampening { get; set; }
    public float WallCheckNormalThreshold { get; set; }
    public float AirOnlyWallOverlapTolerance { get; set; }
    public Vector2 WallJumpForce { get; set; }
    public float WallJumpDuration { get; set; }
    public float WallJumpBufferTime { get; set; }
    public bool WallJumpIgnoresTapCut { get; set; }
    public float WallCheckDistance { get; set; }
    public float CoyoteTime { get; set; }

    public bool IsWallSliding { get; private set; }
    public bool IsWallJumping { get; private set; }
    public bool OnWall { get; private set; }
    public float WallSide { get; private set; }
    public float WallJumpDirection { get; private set; }

    private float wallCoyoteTimer, wallJumpTimer, wallContactTimer, wallReleaseTimer;
    private bool wasWallSliding;
    private float wallSlideBlockedUntil = float.NegativeInfinity;

    public PlayerWallMove(PlayerController owner)
    {
        this.owner = owner;
    }

    public bool IsWallSlideBlocked => Time.time < wallSlideBlockedUntil;

    public void BlockWallSlide(float duration) =>
        wallSlideBlockedUntil = Mathf.Max(wallSlideBlockedUntil, Time.time + duration);

    // Was PlayerController.WallCheckUpdate.
    public void WallCheck()
    {
        OnWall = false;
        if (owner.IsGrounded || owner.IsMovementLockedBySkill || Mathf.Abs(owner.HorizontalInput) < PlayerController.InputDeadzone) return;

        Bounds bounds = owner.CachedBounds;
        float dir = Mathf.Sign(owner.HorizontalInput);
        float rayLen = bounds.extents.x + WallCheckDistance;

        Vector2 head = new(bounds.center.x, bounds.max.y - (bounds.size.y * 0.1f));
        Vector2 chest = new(bounds.center.x, bounds.center.y + (bounds.extents.y * 0.2f));
        Vector2 waist = new(bounds.center.x, bounds.min.y + (bounds.size.y * 0.3f));

        int hits = 0;
        if (CheckWallRay(head, dir, rayLen)) hits++;
        if (CheckWallRay(chest, dir, rayLen)) hits++;
        if (CheckWallRay(waist, dir, rayLen)) hits++;

        if (hits >= 3)
        {
            OnWall = true;
            WallSide = dir;
        }
    }

    private bool CheckWallRay(Vector2 origin, float dir, float len)
    {
        if (!owner.PhysicsChecks.TryGetWallHit(owner.groundLayer, origin, dir, len, WallCheckNormalThreshold, owner.CachedBounds, AirOnlyWallOverlapTolerance, out RaycastHit2D hit))
            return false;

        owner.SetSurfaceProbe(hit.normal, hit.point);
        return true;
    }

    // Was PlayerController.HandleWallSlide.
    public void Slide()
    {
        if (owner.IsFrozenOrSkillLocked || owner.Combat.IsAttacking || owner.IsClimbing || Time.time < wallSlideBlockedUntil)
        {
            IsWallSliding = false;
            wallContactTimer = 0f;
            return;
        }

        bool holdingInput = Mathf.Abs(owner.HorizontalInput) > PlayerController.InputDeadzone;
        wallCoyoteTimer = (OnWall && !owner.IsGrounded && holdingInput) ? CoyoteTime : wallCoyoteTimer - Time.fixedDeltaTime;

        wallReleaseTimer = holdingInput || !IsWallSliding ? WallSlideReleaseGrace : wallReleaseTimer - Time.fixedDeltaTime;
        bool releaseGrace = IsWallSliding && !holdingInput && owner.VerticalInput > -0.5f && wallReleaseTimer > 0f;

        bool wallJustLeft = IsWallJumping && WallSide == -WallJumpDirection;
        bool touchingWall = OnWall && !owner.IsGrounded && (wallCoyoteTimer > 0f || releaseGrace) && !wallJustLeft;
        wallContactTimer = touchingWall ? wallContactTimer + Time.fixedDeltaTime : 0f;

        if (touchingWall && wallContactTimer >= WallSlideGracePeriod)
        {
            if (!IsWallSliding)
            {
                if (owner.FacingDirection != (int)WallSide)
                    owner.FlipTo((int)WallSide);

                owner.Combat.ForceCancelAttack();
                owner.Combat.CancelParry();
                if (owner.Combat.IsSkilling) owner.Combat.EndSkill();
                TutorialEvents.Raise(TutorialEvents.PlayerWallSlid);
            }

            IsWallSliding = true;
            owner.Body.linearVelocityX = 0f;
            if (owner.Body.linearVelocityY > 0f) owner.Body.linearVelocityY *= WallSlideUpwardDampening;
            owner.Body.linearVelocityY = Mathf.Clamp(owner.Body.linearVelocityY, -WallSlideSpeed, float.MaxValue);
        }
        else
        {
            if (IsWallSliding) owner.Animation.StopWallSlideEffect();
            IsWallSliding = false;
        }
    }

    // Was PlayerController.HandleWallJump.
    public void Jump()
    {
        if (owner.IsFrozenOrSkillLocked || owner.IsClimbing) return;

        if (IsWallSliding)
        {
            IsWallJumping = false;
            if (!wasWallSliding) WallJumpDirection = -WallSide;
            wallJumpTimer = WallJumpBufferTime;
            owner.CancelStopWallJump();
        }
        else
        {
            wallJumpTimer -= Time.fixedDeltaTime;
        }

        wasWallSliding = IsWallSliding;

        if (Intents.JumpPressed && wallJumpTimer > 0f)
        {
            IsWallJumping = true;
            TutorialEvents.Raise(TutorialEvents.PlayerWallJumped);
            owner.Combat.ForceCancelAttack();
            owner.Combat.NotifyJumpInputReceived();
            owner.Body.linearVelocity = Vector2.zero;
            owner.Body.AddForce(new Vector2(WallJumpDirection * WallJumpForce.x, WallJumpForce.y), ForceMode2D.Impulse);
            owner.SetSurfaceNormal(new Vector2(-WallJumpDirection, 0f));

            owner.Animation.StopWallSlideEffect();
            owner.Animation.TriggerJumpEffect(true, WallJumpDirection);

            wallJumpTimer = 0f;
            wallContactTimer = 0f;
            IsWallSliding = false;
            Intents.ConsumeJump();

            if (owner.FacingDirection != WallJumpDirection)
                owner.FlipTo((int)WallJumpDirection);

            owner.InvokeStopWallJumping(WallJumpDuration);
        }
    }

    // Was PlayerController.StopWallJumping (Invoke target on the controller).
    public void StopWallJumping()
    {
        IsWallJumping = false;
        if (WallJumpIgnoresTapCut) Intents.ReleaseJumpCut();
    }

    // The climb takes over from a wall jump or wall slide.
    public void EndTakeover()
    {
        IsWallJumping = false;
        IsWallSliding = false;
    }

    // Combat's gravity-zero lock cancels an active slide.
    public void EndSlide() => IsWallSliding = false;
}