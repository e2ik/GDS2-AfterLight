using System.Collections.Generic;
using UnityEngine;

// Pure physics queries for the player body: ground/wall raycasts, platform
// classification, and bounds computation. Deliberately not a MonoBehaviour and
// it owns no serialized state — PlayerController keeps every [SerializeField]
// tuning value in the inspector and passes in what each query needs, so tuned
// values keep working exactly as before.
public class PlayerPhysicsChecks
{
    private readonly Transform playerRoot;
    private readonly RaycastHit2D[] raycastBuffer = new RaycastHit2D[8];

    public PlayerPhysicsChecks(Transform playerRoot)
    {
        this.playerRoot = playerRoot;
    }

    #region Raycasts

    // Closest ground-layer hit along the ray, ignoring anything belonging to the player.
    public RaycastHit2D RaycastIgnoringSelf(LayerMask mask, Vector2 origin, Vector2 direction, float distance)
    {
        ContactFilter2D filter = new ContactFilter2D { useTriggers = true, useLayerMask = true, layerMask = mask };
        int count = Physics2D.Raycast(origin, direction, filter, raycastBuffer, distance);

        RaycastHit2D closest = default;
        float closestDistance = float.MaxValue;

        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = raycastBuffer[i];
            if (hit.collider == null || hit.collider.transform.IsChildOf(playerRoot)) continue;
            if (hit.distance >= closestDistance) continue;

            closest = hit;
            closestDistance = hit.distance;
        }

        return closest;
    }

    #endregion

    #region Platform Queries

    public static bool IsPassThroughCollider(Collider2D platform)
    {
        return platform.GetComponent<PlatformEffector2D>() != null || platform.GetComponentInParent<DropThroughPlatform>() != null;
    }

    public static bool IsMovingPlatformCollider(Collider2D platform)
    {
        if (platform.GetComponentInParent<PositionSwitch>() != null) return true;

        DropThroughPlatform dropThrough = platform.GetComponentInParent<DropThroughPlatform>();
        return dropThrough != null && dropThrough.IsMovingPlatform;
    }

    public bool IsOnMovingPlatform(bool isGrounded, Collider2D groundCollider)
    {
        if (!isGrounded || groundCollider == null) return false;
        return IsMovingPlatformCollider(groundCollider);
    }

    public bool IsRidingPlatform(Collider2D platform, float verticalVelocity)
    {
        DropThroughPlatform dropThrough = platform.GetComponentInParent<DropThroughPlatform>();
        return dropThrough != null && dropThrough.IsRiding(verticalVelocity);
    }

    public static bool IsDroppablePlatform(Collider2D platform)
    {
        if (platform == null) return false;
        DropThroughPlatform dropThrough = platform.GetComponentInParent<DropThroughPlatform>();
        return dropThrough == null || dropThrough.IsDroppable;
    }

    // True when the point above the foot hit is still inside the pass-through platform,
    // i.e. the player is penetrating it rather than standing on top of it.
    public bool IsInsidePassThrough(LayerMask mask, float x, RaycastHit2D footHit, Bounds bodyBounds, float insideTolerance)
    {
        if (footHit.distance <= 0f) return true;

        Vector2 origin = new Vector2(x, bodyBounds.max.y - 0.02f);
        float distance = origin.y - footHit.point.y + 0.02f;

        ContactFilter2D filter = new ContactFilter2D { useTriggers = true, useLayerMask = true, layerMask = mask };
        int count = Physics2D.Raycast(origin, Vector2.down, filter, raycastBuffer, distance);
        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = raycastBuffer[i];
            if (hit.collider != footHit.collider) continue;
            if (hit.distance <= 0f) return true;
            return hit.point.y > footHit.point.y + insideTolerance;
        }

        return false;
    }

    #endregion

    #region Wall Queries

    // Validates a wall ray hit: normal-angle threshold plus the AirOnlyCollisionPlatform
    // rules. The caller applies any resulting state changes (surface normal / hit point).
    public bool TryGetWallHit(LayerMask mask, Vector2 origin, float dir, float len, float normalThreshold, Bounds bodyBounds, float airOnlyOverlapTolerance, out RaycastHit2D hit)
    {
        hit = RaycastIgnoringSelf(mask, origin, Vector2.right * dir, len);
        if (hit.collider == null || Mathf.Abs(hit.normal.x) <= normalThreshold) return false;
        if (hit.collider.TryGetComponent(out AirOnlyCollisionPlatform platform))
        {
            if (!platform.AllowsSolidContactFrom(hit.normal)) return false;
            if (hit.distance < bodyBounds.extents.x - airOnlyOverlapTolerance) return false;
        }

        return true;
    }

    #endregion

    #region Bounds

    // Filters the player's colliders down to the body set used for bounds: skips the edge
    // detection collider (it sits out in front of the body and would stretch the bounds,
    // throwing off the wall, ground and step-up checks) and optionally triggers.
    public Collider2D[] BuildBoundsColliders(Collider2D[] sourceColliders, bool ignoreTriggers, PlayerEdgeDetection edgeDetector)
    {
        Collider2D[] source = sourceColliders;
        if (source == null || source.Length == 0)
            source = playerRoot.GetComponentsInChildren<Collider2D>(true);

        Transform detectorRoot = edgeDetector != null && edgeDetector.gameObject != playerRoot.gameObject ? edgeDetector.transform : null;

        List<Collider2D> result = new List<Collider2D>();
        foreach (Collider2D col in source)
        {
            if (col == null) continue;
            if (detectorRoot != null && col.transform.IsChildOf(detectorRoot)) continue;
            if (ignoreTriggers && col.isTrigger) continue;
            result.Add(col);
        }

        return result.ToArray();
    }

    // Encapsulates the enabled, active colliders into one bounds. Falls back to a unit
    // box at the given center when there is nothing to measure.
    public Bounds ComputeBounds(Collider2D[] colliders, Vector3 fallbackCenter)
    {
        if (colliders == null || colliders.Length == 0) return new Bounds(fallbackCenter, Vector3.one);

        bool found = false;
        Bounds b = new Bounds(fallbackCenter, Vector3.zero);

        foreach (Collider2D col in colliders)
        {
            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;

            if (!found)
            {
                b = col.bounds;
                found = true;
            }
            else
            {
                b.Encapsulate(col.bounds);
            }
        }

        return found ? b : new Bounds(fallbackCenter, Vector3.one);
    }

    #endregion
}