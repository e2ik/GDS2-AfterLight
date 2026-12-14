using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Physics stepping and ground/surface sensing for the player, extracted from PlayerController. Tuning stays on the controller.
public class PlayerMotor
{
    private readonly PlayerController owner;

    // Tuning, pushed in by the controller.
    public float GroundCheckDistance { get; set; }
    public float GroundCheckNormalThreshold { get; set; }
    public float EdgeMargin { get; set; }
    public float PassThroughInsideTolerance { get; set; }
    public float PassThroughPlatformDuration { get; set; }
    public float DropClimbBlockDuration { get; set; }
    public float NormGravity { get; set; }
    public float JumpGravity { get; set; }
    public float FallGravity { get; set; }
    public float PlungeGravity { get; set; }
    public float MaxFallSpeed { get; set; }
    public float MaxPlungeFallSpeed { get; set; }
    public float GroundSnapMaxDistance { get; set; }

    public bool IsGrounded { get; private set; }
    public bool IsOnDropPlatform { get; private set; }
    public bool DeathLocked { get; private set; }
    public Vector2 CurrentSurfaceNormal { get; private set; } = Vector2.up;
    public Vector2 LastHitPoint { get; private set; }
    public Vector2 LastGroundedPos { get; private set; }
    public Bounds CachedBounds { get; private set; }
    public Collider2D GroundCollider => IsGrounded ? groundCollider : null;
    public Collider2D RawGroundCollider => groundCollider;

    private Collider2D groundCollider;
    private Collider2D currentPassThroughPlatform;
    private Collider2D lastGroundCollider;
    private bool groundIsDropPlatform;
    private RigidbodyConstraints2D constraintsBeforeDeath;
    private readonly List<Collider2D> hazardCollidersIgnoredOnDeath = new List<Collider2D>();

    public PlayerMotor(PlayerController owner)
    {
        this.owner = owner;
    }

    // Death lock + bounds refresh. Returns true when the death branch should take over.
    public bool StepPre()
    {
        UpdateDeathLock();
        CachedBounds = ComputePlayerBounds();
        return DeathLocked;
    }

    // The death branch of FixedUpdate: stop upward motion, keep sensing ground and gravity.
    public void DeathStep()
    {
        if (owner.Body.linearVelocityY > 0f) owner.Body.linearVelocityY = 0f;
        GroundCheck();
        UpdateGravity();
        ClampFallSpeed();
    }

    // Ground, drop-platform and wall sensing, in the original order.
    public void Sense()
    {
        GroundCheck();
        UpdateDropPlatformCheck();
        owner.Wall.WallCheck();
    }

    // Gravity + fall clamp, the tail of FixedUpdate.
    public void PostStep()
    {
        UpdateGravity();
        ClampFallSpeed();
    }

    private void ClampFallSpeed()
    {
        Rigidbody2D rb = owner.Body;
        if (rb.bodyType != RigidbodyType2D.Dynamic) return;

        bool plunging = owner.Combat != null && owner.Combat.IsPlunging;
        float cap = plunging ? MaxPlungeFallSpeed : MaxFallSpeed;
        if (cap <= 0f) return;

        if (rb.linearVelocityY < -cap) rb.linearVelocityY = -cap;
    }

    private void SetHazardCollisionIgnored(bool ignore)
    {
        Collider2D[] playerColliders = owner.PlayerColliders;
        if (playerColliders == null) return;

        if (ignore)
        {
            hazardCollidersIgnoredOnDeath.Clear();
            foreach (HazardObj hazard in Object.FindObjectsByType<HazardObj>(FindObjectsSortMode.None))
                foreach (Collider2D col in hazard.GetComponentsInChildren<Collider2D>())
                    if (col != null && !col.isTrigger) hazardCollidersIgnoredOnDeath.Add(col);
        }

        foreach (Collider2D hazardCol in hazardCollidersIgnoredOnDeath)
        {
            if (hazardCol == null) continue;
            foreach (Collider2D playerCol in playerColliders)
                if (playerCol != null) Physics2D.IgnoreCollision(playerCol, hazardCol, ignore);
        }

        if (!ignore) hazardCollidersIgnoredOnDeath.Clear();
    }

    private void UpdateDeathLock()
    {
        bool dead = owner.IsDead;
        if (dead == DeathLocked) return;

        DeathLocked = dead;
        Rigidbody2D rb = owner.Body;
        if (dead)
        {
            constraintsBeforeDeath = rb.constraints;
            rb.linearVelocity = new Vector2(0f, Mathf.Min(0f, rb.linearVelocityY));
            rb.constraints = constraintsBeforeDeath | RigidbodyConstraints2D.FreezePositionX;
            SetHazardCollisionIgnored(true);
        }
        else
        {
            rb.constraints = constraintsBeforeDeath;
            SetHazardCollisionIgnored(false);
        }
    }

    public void SetSurfaceProbe(Vector2 normal, Vector2 point)
    {
        CurrentSurfaceNormal = normal;
        LastHitPoint = point;
    }

    public void SetSurfaceNormal(Vector2 normal) => CurrentSurfaceNormal = normal;

    public bool SnapToGroundInternal(float maxDistance)
    {
        Rigidbody2D rb = owner.Body;
        if (rb == null) return false;
        if (maxDistance <= 0f) maxDistance = GroundSnapMaxDistance;

        Physics2D.SyncTransforms();
        Bounds bounds = ComputePlayerBounds();

        Vector2 origin = new Vector2(bounds.center.x, bounds.center.y);
        float castDistance = bounds.extents.y + maxDistance;

        bool previousStartInColliders = Physics2D.queriesStartInColliders;
        Physics2D.queriesStartInColliders = false;
        RaycastHit2D hit = owner.RaycastIgnoringSelf(origin, Vector2.down, castDistance);
        Physics2D.queriesStartInColliders = previousStartInColliders;

        if (hit.collider == null || hit.normal.y <= GroundCheckNormalThreshold) return false;

        float offset = hit.point.y - bounds.min.y;
        Vector3 position = owner.Self.position + new Vector3(0f, offset, 0f);

        owner.Self.position = position;
        rb.position = position;
        rb.linearVelocity = Vector2.zero;

        Physics2D.SyncTransforms();
        CachedBounds = ComputePlayerBounds();
        GroundCheck();
        return true;
    }

    private bool RaycastGroundAt(Vector2 origin, float distance, out RaycastHit2D hit)
    {
        hit = owner.PhysicsChecks.RaycastIgnoringSelf(owner.groundLayer, origin, Vector2.down, distance);
        if (hit.collider == null || hit.normal.y <= GroundCheckNormalThreshold) return false;
        if (hit.collider == currentPassThroughPlatform) return false;
        Rigidbody2D rb = owner.Body;
        if (rb.linearVelocityY > 0f && hit.collider.GetComponent<PlatformEffector2D>() != null && !owner.PhysicsChecks.IsRidingPlatform(hit.collider, rb.linearVelocityY))
            return false;

        if (hit.collider.TryGetComponent(out AirOnlyCollisionPlatform platform) && !platform.AllowsSolidContactFrom(hit.normal))
            return false;

        if (PlayerPhysicsChecks.IsPassThroughCollider(hit.collider) && owner.PhysicsChecks.IsInsidePassThrough(owner.groundLayer, origin.x, hit, CachedBounds, PassThroughInsideTolerance))
        {
            if (!owner.IsClimbing && rb.linearVelocityY <= 0f && currentPassThroughPlatform != hit.collider && !PlayerPhysicsChecks.IsMovingPlatformCollider(hit.collider))
                owner.StartCoroutine(DisableCollisionRoutine(hit.collider));
            return false;
        }

        return true;
    }

    private void GroundCheck()
    {
        Bounds bounds = CachedBounds;
        Vector2 leftFoot = new(bounds.min.x + EdgeMargin, bounds.min.y + 0.02f);
        Vector2 rightFoot = new(bounds.max.x - EdgeMargin, bounds.min.y + 0.02f);
        float dist = GroundCheckDistance + 0.04f;

        bool rightGrounded = false;
        bool leftGrounded = false;

        groundCollider = null;

        if (RaycastGroundAt(leftFoot, dist, out RaycastHit2D leftHit))
        {
            IsGrounded = true;
            groundCollider = leftHit.collider;
            CurrentSurfaceNormal = leftHit.normal;
            LastHitPoint = leftHit.point;

            leftGrounded = true;
            if (RaycastGroundAt(rightFoot, dist, out RaycastHit2D hit))
                rightGrounded = true;
        }
        else if (RaycastGroundAt(rightFoot, dist, out RaycastHit2D rightHit))
        {
            IsGrounded = true;
            groundCollider = rightHit.collider;
            CurrentSurfaceNormal = rightHit.normal;
            LastHitPoint = rightHit.point;

            rightGrounded = true;
            if (RaycastGroundAt(leftFoot, dist, out RaycastHit2D hit))
                leftGrounded = true;
        }
        else
        {
            IsGrounded = false;
        }

        if (IsGrounded && leftGrounded && rightGrounded)
            LastGroundedPos = owner.Self.position;
    }

    private void UpdateDropPlatformCheck()
    {
        if (groundCollider != lastGroundCollider)
        {
            lastGroundCollider = groundCollider;
            groundIsDropPlatform = groundCollider != null
                && groundCollider.GetComponent<PlatformEffector2D>() != null
                && !PlayerPhysicsChecks.IsMovingPlatformCollider(groundCollider);
        }

        bool onDropPlatform = IsGrounded && groundIsDropPlatform && PlayerPhysicsChecks.IsDroppablePlatform(groundCollider);
        if (onDropPlatform && !IsOnDropPlatform)
            Tutorial.TutorialEvents.Raise(Tutorial.TutorialEvents.PlayerOnDropPlatform);

        IsOnDropPlatform = onDropPlatform;
    }

    private void UpdateGravity()
    {
        Rigidbody2D rb = owner.Body;
        if (owner.IsGravityZeroed)
        {
            rb.gravityScale = 0f;
        }
        else if (owner.Combat.IsPlunging && !owner.IsBouncing)
            rb.gravityScale = PlungeGravity;
        else
            rb.gravityScale = rb.linearVelocityY switch
            {
                > 0.1f => JumpGravity,
                < -0.1f => FallGravity,
                _ => NormGravity
            };
    }

    public bool TryPassThroughPlatform()
    {
        Bounds bounds = CachedBounds;
        RaycastHit2D hit = owner.PhysicsChecks.RaycastIgnoringSelf(owner.groundLayer, bounds.center, Vector2.down, bounds.extents.y + 0.2f);

        if (hit.collider != null && hit.collider.GetComponent<PlatformEffector2D>() != null)
        {
            if (!PlayerPhysicsChecks.IsDroppablePlatform(hit.collider)) return false;
            owner.StartCoroutine(DisableCollisionRoutine(hit.collider));
            return true;
        }
        return false;
    }

    private IEnumerator DisableCollisionRoutine(Collider2D platform)
    {
        currentPassThroughPlatform = platform;
        owner.ClimbObject.BlockForDrop(DropClimbBlockDuration);

        foreach (var col in owner.PlayerColliders) Physics2D.IgnoreCollision(col, platform, true);
        yield return new WaitForSeconds(PassThroughPlatformDuration);
        foreach (var col in owner.PlayerColliders) if (platform != null) Physics2D.IgnoreCollision(col, platform, false);

        if (currentPassThroughPlatform == platform) currentPassThroughPlatform = null;
    }

    public bool IsAboutToLand(out RaycastHit2D hitInfo, float lookAheadDistance = 0.5f)
    {
        hitInfo = default;
        Rigidbody2D rb = owner.Body;

        if (IsGrounded || rb.linearVelocityY >= -0.1f) return false;

        Bounds bounds = CachedBounds;
        Vector2 leftFoot = new(bounds.min.x + EdgeMargin, bounds.min.y);
        Vector2 rightFoot = new(bounds.max.x - EdgeMargin, bounds.min.y);

        float dynamicDist = Mathf.Min(Mathf.Abs(rb.linearVelocityY) * Time.fixedDeltaTime + lookAheadDistance, 1.5f);

        if (RaycastGroundAt(leftFoot, dynamicDist, out hitInfo)) return true;
        if (RaycastGroundAt(rightFoot, dynamicDist, out hitInfo)) return true;

        return false;
    }

    public Collider2D[] BuildBoundsColliders()
    {
        if (owner.BodyCollider != null) return new[] { owner.BodyCollider };

        Collider2D[] playerColliders = owner.PlayerColliders;
        if (playerColliders == null || playerColliders.Length == 0)
            playerColliders = owner.GetComponentsInChildren<Collider2D>(true);

        return owner.PhysicsChecks.BuildBoundsColliders(playerColliders, owner.BoundsIgnoreTriggers, owner.GetComponentInChildren<PlayerEdgeDetection>(true));
    }

    public Bounds ComputePlayerBounds()
    {
        return owner.PhysicsChecks.ComputeBounds(owner.BoundsColliders, owner.Self.position);
    }
}