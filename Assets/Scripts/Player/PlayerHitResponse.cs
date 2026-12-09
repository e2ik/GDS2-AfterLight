using System.Collections;
using Enemies;
using UnityEngine;

// Handles everything the player body does when hit or when touching enemies:
// knockback, hit stagger, bounce states, enemy body collisions, and the
// drop-through/overlap resolution for standing on tall enemies.
// Extracted from PlayerController; the tuning values live here on the player object.
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerHitResponse : MonoBehaviour
{
    [Header("Enemy Body Collision")]
    [SerializeField] private bool enemyBodyCollisionKnockback = true;
    [SerializeField] private AttackForce enemyBodyCollisionForce = AttackForce.Light;
    [SerializeField] private float enemyBodyAirKnockbackForce = 8f;
    [SerializeField] private float enemyBodyAirStaggerDuration = 0.1f;
    [SerializeField, Range(0f, 90f)] private float enemyBodyAirKnockbackAngle = 45f;
    [SerializeField, Min(0f)] private float enemyStandDropDelay = 0.1f;
    [SerializeField, Min(0f)] private float enemyStandIgnoreDuration = 0.4f;
    [SerializeField, Min(0f)] private float enemyStandMaxIgnoreDuration = 3f;
    [SerializeField, Min(0f)] private float enemyOverlapPushSpeed = 4f;
    [SerializeField, Min(0f)] private float enemyDropMinHeightRatio = 1.25f;
    [SerializeField, Min(0f)] private float enemyBounceMemory = 2f;

    private Collider2D lastBouncedEnemy;
    private float lastBouncedEnemyTime = -100f;

    private Collider2D standingOnEnemyCollider;
    private float standingOnEnemySince;

    [Header("Stagger & Bounce")]
    [SerializeField] private float bounceDuration = 0.2f;
    public float BounceDuration => bounceDuration;
    [SerializeField] private float lightForce = 8f, lightStaggerDuration = 0.1f;
    [SerializeField] private float mediumForce = 10f, mediumStaggerDuration = 0.2f;
    [SerializeField] private float heavyForce = 14f, heavyStaggerDuration = 0.4f;

    private bool isStaggered, isBouncing;
    public bool IsStaggered => isStaggered;
    public bool IsBouncing => isBouncing;

    private Coroutine hitStaggerRoutine;
    private Coroutine bounceRoutine;

    private PlayerController movement;
    private PlayerCombatController combat;
    private PlayerAnimation playerAnimation;
    private PlayerStats stats;
    private Rigidbody2D rb;
    private Collider2D[] playerColliders;

    private bool IsDeadNow => stats != null && stats.IsDead;

    private void Awake()
    {
        Player player = GetComponent<Player>();
        movement = GetComponent<PlayerController>();
        combat = player.CombatController;
        playerAnimation = player.Animation;
        stats = player.Stats;
        rb = GetComponent<Rigidbody2D>();
        playerColliders = GetComponentsInChildren<Collider2D>(true);
    }

    #region Knockback & Stagger

    private readonly struct KnockbackData
    {
        public readonly float Force;
        public readonly float StaggerDuration;

        public KnockbackData(float force, float staggerDuration)
        {
            Force = force;
            StaggerDuration = staggerDuration;
        }
    }

    public void ApplyKnockback(Vector2 sourcePosition, AttackForce attackForce, bool applyStagger = true, bool playHurtAnimation = true)
    {
        if (movement.IsPhysicsSuspended) return;

        movement.CancelClimb();
        movement.CancelHeal();
        combat.ForceCancelAttack();
        if (applyStagger && playHurtAnimation) playerAnimation.PlayHurtAnimation();

        KnockbackData data = attackForce switch
        {
            AttackForce.Light => new KnockbackData(lightForce, lightStaggerDuration),
            AttackForce.Medium => new KnockbackData(mediumForce, mediumStaggerDuration),
            AttackForce.Heavy => new KnockbackData(heavyForce, heavyStaggerDuration),
            _ => new KnockbackData(0f, 0f)
        };

        PushAway(sourcePosition, data.Force, data.StaggerDuration, applyStagger);
    }

    public void ApplyKnockback(Vector2 sourcePosition, float force, float staggerDuration, bool applyStagger = true, bool playHurtAnimation = true, Vector2? directionOverride = null)
    {
        if (movement.IsPhysicsSuspended) return;

        movement.CancelClimb();
        movement.CancelHeal();
        combat.ForceCancelAttack();
        if (applyStagger && playHurtAnimation) playerAnimation.PlayHurtAnimation();

        PushAway(sourcePosition, force, staggerDuration, applyStagger, directionOverride);
    }

    private void PushAway(Vector2 sourcePosition, float force, float staggerDuration, bool applyStagger, Vector2? directionOverride = null)
    {
        if (IsDeadNow) return;

        if (force > 0f)
        {
            Vector2 dir = directionOverride.HasValue
                ? directionOverride.Value.normalized
                : ((Vector2)transform.position - sourcePosition).normalized;
            if (movement.IsDashing) movement.CancelDash();
            rb.linearVelocity = Vector2.zero;
            rb.AddForce(dir * force, ForceMode2D.Impulse);
        }

        if (applyStagger && staggerDuration > 0f) StartHitStagger(staggerDuration);
    }

    public void StartHitStagger(float duration)
    {
        if (hitStaggerRoutine != null) StopCoroutine(hitStaggerRoutine);
        hitStaggerRoutine = StartCoroutine(HitStaggerCoroutine(duration));
    }

    private IEnumerator HitStaggerCoroutine(float duration)
    {
        isStaggered = true;
        yield return new WaitForSeconds(duration);
        isStaggered = false;
        hitStaggerRoutine = null;
    }

    public void ApplyBounceImpulse(Vector2 sourcePosition, float force)
    {
        if (movement.IsPhysicsSuspended || IsDeadNow) return;

        movement.CancelClimb();
        Vector2 dir = ((Vector2)transform.position - sourcePosition).normalized;
        rb.linearVelocity = Vector2.zero;
        rb.AddForce(dir * force, ForceMode2D.Impulse);
    }

    public void ApplyBounceImpulseInDirection(Vector2 direction, float force)
    {
        if (movement.IsPhysicsSuspended || IsDeadNow) return;

        movement.CancelClimb();
        rb.linearVelocity = Vector2.zero;
        rb.AddForce(direction.normalized * force, ForceMode2D.Impulse);
    }

    public void TriggerBounce(Vector2 sourcePosition, float force, float duration)
    {
        if (movement.IsPhysicsSuspended || IsDeadNow) return;

        movement.CancelClimb();
        movement.CancelHeal();
        combat.ForceCancelAttack();

        Vector2 dir = ((Vector2)transform.position - sourcePosition).normalized;
        rb.linearVelocity = Vector2.zero;
        rb.AddForce(dir * force, ForceMode2D.Impulse);

        PlayBounceState(duration);
    }

    public void PlayBounceState(float duration)
    {
        if (movement.IsPhysicsSuspended) return;

        if (bounceRoutine != null) StopCoroutine(bounceRoutine);
        bounceRoutine = StartCoroutine(BounceCoroutine(duration));
    }

    private IEnumerator BounceCoroutine(float duration)
    {
        isBouncing = true;
        yield return new WaitForSeconds(duration);
        isBouncing = false;
        bounceRoutine = null;
    }

    #endregion

    #region Enemy Body Collision

    private void OnCollisionEnter2D(Collision2D col) => HandleEnemyBodyCollision(col);

    private void OnCollisionStay2D(Collision2D col) => HandleStandingOnEnemy(col);

    private void HandleStandingOnEnemy(Collision2D col)
    {
        if (((1 << col.collider.gameObject.layer) & combat.enemyLayer) == 0) return;

        if (!IsTopContact(col) || !IsTallEnemy(col.collider) || lastBouncedEnemy != col.collider)
        {
            if (standingOnEnemyCollider == col.collider) standingOnEnemyCollider = null;
            return;
        }

        if (standingOnEnemyCollider != col.collider)
        {
            standingOnEnemyCollider = col.collider;
            standingOnEnemySince = Time.time;
            return;
        }

        if (Time.time - standingOnEnemySince < enemyStandDropDelay) return;

        standingOnEnemyCollider = null;
        StartCoroutine(IgnoreEnemyCollisionRoutine(col.collider));
    }

    private bool HasRecentlyBouncedOn(Collider2D enemyCollider)
    {
        return enemyCollider != null && lastBouncedEnemy == enemyCollider && Time.time - lastBouncedEnemyTime <= enemyBounceMemory;
    }

    private bool IsTallEnemy(Collider2D enemyCollider)
    {
        if (enemyCollider == null) return false;
        return enemyCollider.bounds.size.y >= movement.BodyBounds.size.y * enemyDropMinHeightRatio;
    }

    private static bool IsTopContact(Collision2D col)
    {
        for (int i = 0; i < col.contactCount; i++)
        {
            if (col.GetContact(i).normal.y > 0.5f) return true;
        }
        return false;
    }

    private IEnumerator IgnoreEnemyCollisionRoutine(Collider2D enemyCollider)
    {
        if (enemyCollider == null || playerColliders == null) yield break;

        foreach (var c in playerColliders)
            if (c != null) Physics2D.IgnoreCollision(c, enemyCollider, true);

        float elapsed = 0f;
        while (enemyCollider != null && elapsed < enemyStandMaxIgnoreDuration)
        {
            bool overlapping = IsOverlappingCollider(enemyCollider);
            if (elapsed >= enemyStandIgnoreDuration && !overlapping) break;

            if (overlapping && movement.IsGrounded && !movement.IsPhysicsSuspended)
                PushOutOfEnemy(enemyCollider);

            elapsed += Time.fixedDeltaTime;
            yield return new WaitForFixedUpdate();
        }

        foreach (var c in playerColliders)
            if (c != null && enemyCollider != null) Physics2D.IgnoreCollision(c, enemyCollider, false);
    }

    private void PushOutOfEnemy(Collider2D enemyCollider)
    {
        if (enemyOverlapPushSpeed <= 0f) return;

        Bounds bounds = movement.BodyBounds;
        float offset = bounds.center.x - enemyCollider.bounds.center.x;
        float dir = Mathf.Abs(offset) > 0.01f ? Mathf.Sign(offset) : movement.FacingDirection;

        float checkDistance = bounds.extents.x + 0.05f;
        if (movement.RaycastIgnoringSelf(bounds.center, new Vector2(dir, 0f), checkDistance).collider != null)
        {
            dir = -dir;
            if (movement.RaycastIgnoringSelf(bounds.center, new Vector2(dir, 0f), checkDistance).collider != null) return;
        }

        rb.MovePosition(rb.position + new Vector2(dir * enemyOverlapPushSpeed * Time.fixedDeltaTime, 0f));
    }

    private bool IsOverlappingCollider(Collider2D other)
    {
        if (other == null || !other.enabled) return false;

        foreach (var c in playerColliders)
        {
            if (c == null || !c.enabled || c.isTrigger) continue;
            if (c.Distance(other).isOverlapped) return true;
        }
        return false;
    }

    private void HandleEnemyBodyCollision(Collision2D col)
    {
        if (!enemyBodyCollisionKnockback) return;
        if (((1 << col.collider.gameObject.layer) & combat.enemyLayer) == 0) return;
        if (!col.collider.transform.root.TryGetComponent(out EnemyHealth _)) return;

        if (IsTopContact(col) && IsTallEnemy(col.collider))
        {
            if (HasRecentlyBouncedOn(col.collider))
            {
                standingOnEnemyCollider = null;
                StartCoroutine(IgnoreEnemyCollisionRoutine(col.collider));
                return;
            }

            lastBouncedEnemy = col.collider;
            lastBouncedEnemyTime = Time.time;
        }

        if (movement.IsGrounded)
            ApplyKnockback(col.transform.position, enemyBodyCollisionForce, applyStagger: true, playHurtAnimation: false);
        else
        {
            float away = transform.position.x >= col.transform.position.x ? 1f : -1f;
            float radians = enemyBodyAirKnockbackAngle * Mathf.Deg2Rad;
            Vector2 airDirection = new Vector2(away * Mathf.Cos(radians), Mathf.Sin(radians));
            ApplyKnockback(col.transform.position, enemyBodyAirKnockbackForce, enemyBodyAirStaggerDuration, applyStagger: true, playHurtAnimation: false, directionOverride: airDirection);
        }
    }

    #endregion
}