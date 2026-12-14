using UnityEngine;
using Tutorial;

// Edge-climb state machine, extracted from PlayerController. Tuning stays on the controller.
public class PlayerClimb
{
    private readonly PlayerController owner;
    private readonly PlayerEdgeDetection edgeDetection;

    // Tuning, mirrored from the controller's serialized fields.
    public Vector2 ClimbStartOffset;
    public Vector2 ClimbEndOffset;
    public bool ClimbEndFeetOnLedge = true;
    public bool UseGroundedClimbStartOffset;
    public Vector2 GroundedClimbStartOffset;
    public bool DebugClimb;
    public float ClimbEndClearance = 0.01f;
    public float ClimbTimeout = 1.5f;
    public float ClimbCooldown = 0.1f;

    public bool IsClimbing { get; private set; }

    // True while a climbable ledge is beside the player (was controller.onEdge).
    public bool OnEdge { get; private set; }

    private bool canClimbEdge = true;
    private float climbBlockedUntil;
    private float climbStartTime;
    private bool climbMadeKinematic;
    private Vector2 climbStartPos;
    private Vector2 climbEndPos;

    public PlayerClimb(PlayerController owner, PlayerEdgeDetection edgeDetection)
    {
        this.owner = owner;
        this.edgeDetection = edgeDetection;
    }

    // Called by the controller when the player drops through a platform.
    public void BlockForDrop(float duration) => climbBlockedUntil = Time.time + duration;

    // Re-enables climbing after the post-climb cooldown (invoked by the controller).
    public void AllowClimb() => canClimbEdge = true;

    // Was PlayerController.HandleEdgeClimb.
    public void Handle()
    {
        if (IsClimbing)
        {
            owner.Body.linearVelocity = Vector2.zero;
            if (Time.time - climbStartTime >= ClimbTimeout) Finish();
            return;
        }

        OnEdge = false;
        if (edgeDetection == null || !canClimbEdge || Time.time < climbBlockedUntil) return;
        if (!owner.InputEnabled || owner.IsFrozenOrSkillLocked || owner.IsStaggered || owner.IsBouncing || owner.IsDashing) return;
        if (owner.PhysicsChecks.IsOnMovingPlatform(owner.IsGrounded, owner.RawGroundCollider)) return;
        PlayerCombatController combat = owner.Combat;
        if (combat != null && (combat.IsAttacking || combat.IsSkilling || combat.IsChargeInputHeld || combat.IsPlunging)) return;

        // Look for a ledge on the side being pressed toward, not the side being faced.
        bool pressing = Mathf.Abs(owner.HorizontalInput) > PlayerController.InputDeadzone;
        int dir = pressing ? (owner.HorizontalInput > 0f ? 1 : -1) : owner.FacingDirection;

        bool groundedSearch = UseGroundedClimbStartOffset && owner.IsGrounded;
        if (!edgeDetection.TryFindLedge(owner.CachedBounds, dir, groundedSearch, out Vector2 corner)) return;
        OnEdge = true;

        // Only climb while holding toward the ledge.
        if (pressing) StartClimb(corner, dir);
    }

    private void StartClimb(Vector2 corner, int dir)
    {
        canClimbEdge = false;
        IsClimbing = true;
        TutorialEvents.Raise(TutorialEvents.PlayerClimbed);
        climbStartTime = Time.time;

        owner.Combat.CancelAllActions();

        // The climb takes over from a wall jump or wall slide.
        owner.EndWallJumpTakeover();

        if (owner.FacingDirection != dir) owner.FlipTo(dir);

        bool groundedClimb = UseGroundedClimbStartOffset && owner.IsGrounded;
        Vector2 startOffset = groundedClimb ? GroundedClimbStartOffset : ClimbStartOffset;
        climbStartPos = corner + new Vector2(startOffset.x * dir, startOffset.y);

        if (DebugClimb) Debug.Log($"[Climb] {(groundedClimb ? "grounded" : "air")} climb, ledge height above feet {corner.y - owner.CachedBounds.min.y:F2}", owner.Self);
        climbEndPos = corner + new Vector2(ClimbEndOffset.x * dir, ClimbEndOffset.y);

        if (ClimbEndFeetOnLedge)
        {
            float feetOffset = owner.Body.position.y - owner.CachedBounds.min.y;
            climbEndPos.y = corner.y + feetOffset + ClimbEndClearance;
        }

        owner.Body.linearVelocity = Vector2.zero;
        owner.Body.gravityScale = 0f;

        if (groundedClimb && owner.Body.bodyType == RigidbodyType2D.Dynamic)
        {
            owner.Body.bodyType = RigidbodyType2D.Kinematic;
            climbMadeKinematic = true;
        }

        owner.TeleportTo(climbStartPos);
    }

    // Animation-event entry point (was PlayerController.Climb).
    public void Finish()
    {
        // Ignore a late event from a climb that was already cancelled or finished.
        if (!IsClimbing) return;

        IsClimbing = false;
        owner.TeleportTo(climbEndPos);
        RestoreClimbBodyType();
        owner.Body.linearVelocity = Vector2.zero;
        owner.InvokeClimbCooldown(ClimbCooldown);
    }

    // Stops a climb part-way (knockback, bounce, physics suspended) without moving the player.
    public void Cancel()
    {
        if (!IsClimbing) return;

        IsClimbing = false;
        RestoreClimbBodyType();
        owner.InvokeClimbCooldown(ClimbCooldown);
    }

    private void RestoreClimbBodyType()
    {
        if (!climbMadeKinematic) return;

        climbMadeKinematic = false;
        owner.Body.bodyType = RigidbodyType2D.Dynamic;
    }
}