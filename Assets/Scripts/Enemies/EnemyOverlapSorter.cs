using UnityEngine;
using UnityEngine.Rendering;

namespace Enemies
{
    // Ranks overlapping enemies' sorting order; added to every Enemy in Awake.
    public class EnemyOverlapSorter : MonoBehaviour
    {
        Enemy _owner;
        bool _raiseOnOverlap;
        float _padding;
        SortingGroup _group;
        int _baseOrder;
        bool _registered;

        public void Init(Enemy owner, bool raiseOnOverlap, float padding)
        {
            _owner = owner;
            _raiseOnOverlap = raiseOnOverlap;
            _padding = padding;
        }

        public void Setup()
        {
            if (!_raiseOnOverlap || _owner.SpriteRenderer == null) return;

            if (_group == null)
            {
                _group = _owner.GetComponent<SortingGroup>();
                if (_group == null)
                {
                    _group = _owner.gameObject.AddComponent<SortingGroup>();
                    _group.sortingLayerID = _owner.SpriteRenderer.sortingLayerID;
                    _group.sortingOrder = _owner.SpriteRenderer.sortingOrder;
                }
                _baseOrder = _group.sortingOrder;
            }

            if (!_registered) { EnemyRegistry.Ensure().SortedEnemies.Add(_owner); _registered = true; }
        }

        public void Update()
        {
            if (!_raiseOnOverlap || _group == null || _owner.SpriteRenderer == null) return;
            if (_owner.IsIdleAndFar()) return;

            Bounds bounds = _owner.SpriteRenderer.bounds;
            bounds.Expand(_padding * 2f);
            int rank = 0;

            for (int i = 0; i < EnemyRegistry.Ensure().SortedEnemies.Count; i++)
            {
                Enemy other = EnemyRegistry.Ensure().SortedEnemies[i];
                if (other == null || other == _owner || other.SpriteRenderer == null || other.OverlapSorter == null) continue;
                if (other.OverlapSorter._group.sortingLayerID != _group.sortingLayerID) continue;
                if (other.OverlapSorter._baseOrder != _baseOrder) continue;
                if (!other.SpriteRenderer.enabled || !bounds.Intersects(other.SpriteRenderer.bounds)) continue;
                if (WinsSortingAgainst(other)) rank++;
            }

            int order = _baseOrder + rank;
            if (_group.sortingOrder != order) _group.sortingOrder = order;
        }

        public void Teardown()
        {
            if (_registered) { EnemyRegistry.Ensure().SortedEnemies.Remove(_owner); _registered = false; }
            if (_group != null) _group.sortingOrder = _baseOrder;
        }

        bool WinsSortingAgainst(Enemy other)
        {
            if (_owner.IsAttacking != other.IsAttacking) return _owner.IsAttacking;
            return EntityId.ToULong(_owner.GetEntityId()) > EntityId.ToULong(other.GetEntityId());
        }
    }
}