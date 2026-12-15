using System.Collections.Generic;
using UnityEngine;

// Attack-hitbox geometry: overlap queries, body clamping, wall blocking, bounce point.
public class PlayerAttackReach
{
    private static readonly Collider2D[] circleHits = new Collider2D[32];
    private static readonly Collider2D[] boxHits = new Collider2D[32];
    private readonly RaycastHit2D[] blockHits = new RaycastHit2D[8];
    private readonly List<Collider2D> hits = new List<Collider2D>();

    public LayerMask EnemyLayer;
    public LayerMask AttackBlockMask;
    public bool BlockAttacksThroughWalls = true;
    public bool DebugReach;
    public float DebugLineDuration = 0.5f;

    public List<Collider2D> ResolveCircle(Vector2 center, float radius)
    {
        ContactFilter2D filter = new ContactFilter2D { useTriggers = true, useLayerMask = true, layerMask = EnemyLayer };
        int count = Physics2D.OverlapCircle(center, radius, filter, circleHits);
        hits.Clear();
        for (int i = 0; i < count; i++) if (circleHits[i] != null) hits.Add(circleHits[i]);
        return hits;
    }

    public List<Collider2D> ResolveBox(Vector2 center, Vector2 range)
    {
        ContactFilter2D filter = new ContactFilter2D { useTriggers = true, useLayerMask = true, layerMask = EnemyLayer };
        int count = Physics2D.OverlapBox(center, range, 0f, filter, boxHits);
        hits.Clear();
        for (int i = 0; i < count; i++) if (boxHits[i] != null) hits.Add(boxHits[i]);
        return hits;
    }

    public void ClampBottom(ref Vector2 center, ref Vector2 range, Bounds body, float padding)
    {
        float minY = body.min.y + padding;
        float bottom = center.y - range.y * 0.5f;
        if (bottom >= minY) return;
        float top = center.y + range.y * 0.5f;
        bottom = Mathf.Min(minY, top - 0.01f);
        range.y = top - bottom;
        center.y = (top + bottom) * 0.5f;
    }

    public void ClampTop(ref Vector2 center, ref Vector2 range, Bounds body, float padding)
    {
        float maxY = body.max.y + padding;
        float top = center.y + range.y * 0.5f;
        if (top <= maxY) return;
        float bottom = center.y - range.y * 0.5f;
        top = Mathf.Max(maxY, bottom + 0.01f);
        range.y = top - bottom;
        center.y = (top + bottom) * 0.5f;
    }

    public bool IsBlocked(Collider2D target, Transform root, Bounds body)
    {
        if (!BlockAttacksThroughWalls || AttackBlockMask.value == 0) return false;
        Vector2 targetPoint = target.ClosestPoint(body.center);
        float inset = Mathf.Min(0.1f, body.extents.y * 0.5f);
        Vector2 start = new Vector2(body.center.x, Mathf.Clamp(targetPoint.y, body.min.y + inset, body.max.y - inset));
        if ((targetPoint - start).sqrMagnitude < 0.0001f) return false;

        ContactFilter2D filter = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = AttackBlockMask };
        int count = Physics2D.Linecast(start, targetPoint, filter, blockHits);
        for (int i = 0; i < count; i++)
        {
            Collider2D hit = blockHits[i].collider;
            if (hit == null || hit.transform.IsChildOf(root)) continue;
            if (hit.transform.root == target.transform.root) continue;
            if (IsPassThroughBlocker(hit)) continue;
            if (DebugReach)
            {
                Debug.DrawLine(start, blockHits[i].point, Color.red, DebugLineDuration);
                Debug.DrawLine(blockHits[i].point, targetPoint, new Color(1f, 0.5f, 0f), DebugLineDuration);
            }
            return true;
        }
        if (DebugReach) Debug.DrawLine(start, targetPoint, Color.green, DebugLineDuration);
        return false;
    }

    public List<Collider2D> FilterHurtboxes(Collider2D[] colliders, Transform root, Bounds body)
    {
        List<Collider2D> valid = new List<Collider2D>();
        foreach (var col in colliders)
            if (col.CompareTag("EnemyHurtBox") && col.transform.root.TryGetComponent(out Enemies.EnemyHealth _) && !IsBlocked(col, root, body))
                valid.Add(col);
        return valid;
    }

    public Vector2 ClosestBouncePoint(Vector2 origin, List<Collider2D> enemies)
    {
        Vector2 closest = enemies[0].transform.position;
        float closestDist = ((Vector2)enemies[0].transform.position - origin).sqrMagnitude;
        for (int i = 1; i < enemies.Count; i++)
        {
            float dist = ((Vector2)enemies[i].transform.position - origin).sqrMagnitude;
            if (dist < closestDist) { closest = enemies[i].transform.position; closestDist = dist; }
        }
        return closest;
    }

    private static bool IsPassThroughBlocker(Collider2D col)
    {
        return col.usedByEffector
               || col.GetComponentInParent<PlatformEffector2D>() != null
               || col.GetComponentInParent<DropThroughPlatform>() != null
               || col.GetComponentInParent<AirOnlyCollisionPlatform>() != null;
    }
}