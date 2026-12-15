using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Grid navigation, equip-slot linking and slot scrolling for the inventory window.
public class InventorySlotNavigator
{
    private struct SlotNode
    {
        public Selectable Selectable;
        public float X;
        public float Y;
    }

    private readonly Transform slotContainer;
    private readonly ScrollRect scrollRect;
    private readonly bool wrapNavigation;
    private readonly bool linkEquipSlots;
    private readonly float scrollPadding;
    private readonly float scrollSpeed;
    private readonly List<EquipmentSlot> equipSlots;

    private readonly List<SlotNode> navNodes = new List<SlotNode>();
    private readonly List<List<SlotNode>> navRows = new List<List<SlotNode>>();

    private bool isScrolling;
    private float scrollTarget;
    private int lastObservedSlotIndex = -1;

    public Button DeleteWorseButton;
    public int RememberedSlotIndex { get; private set; }

    public InventorySlotNavigator(Transform slotContainer, ScrollRect scrollRect, bool wrapNavigation, bool linkEquipSlots,
        float scrollPadding, float scrollSpeed, List<EquipmentSlot> equipSlots)
    {
        this.slotContainer = slotContainer;
        this.scrollRect = scrollRect;
        this.wrapNavigation = wrapNavigation;
        this.linkEquipSlots = linkEquipSlots;
        this.scrollPadding = scrollPadding;
        this.scrollSpeed = scrollSpeed;
        this.equipSlots = equipSlots;
    }

    public void Reset()
    {
        RememberedSlotIndex = 0;
        lastObservedSlotIndex = -1;
        isScrolling = false;
    }

    public void TrackSelection()
    {
        int index = GetSelectedSlotIndex();
        if (index < 0 || index == lastObservedSlotIndex) return;

        lastObservedSlotIndex = index;
        RememberedSlotIndex = index;
        ScrollToSlot(index, false);
    }

    public int GetSelectedSlotIndex()
    {
        GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (selected == null || selected.transform == slotContainer || !selected.transform.IsChildOf(slotContainer)) return -1;

        Transform t = selected.transform;
        while (t.parent != slotContainer) t = t.parent;
        return t.GetSiblingIndex();
    }

    public bool RestoreSelectedSlot(int index)
    {
        if (index < 0 || slotContainer.childCount == 0) return false;

        int clamped = Mathf.Min(index, slotContainer.childCount - 1);
        Selectable target = slotContainer.GetChild(clamped).GetComponentInChildren<Selectable>();
        if (target == null) return false;

        lastObservedSlotIndex = clamped;
        EventSystem.current?.SetSelectedGameObject(target.gameObject);
        ScrollToSlot(clamped, true);
        return true;
    }

    public void UpdateScroll()
    {
        if (!isScrolling || scrollRect == null) return;

        float current = scrollRect.verticalNormalizedPosition;
        float next = Mathf.Lerp(current, scrollTarget, 1f - Mathf.Exp(-scrollSpeed * Time.unscaledDeltaTime));

        if (Mathf.Abs(next - scrollTarget) < 0.0005f)
        {
            next = scrollTarget;
            isScrolling = false;
        }

        scrollRect.StopMovement();
        scrollRect.verticalNormalizedPosition = next;
    }

    public void ScrollToTop()
    {
        isScrolling = false;
        if (scrollRect != null) scrollRect.verticalNormalizedPosition = 1f;
    }

    public void Build()
    {
        navNodes.Clear();
        navRows.Clear();

        for (int i = 0; i < slotContainer.childCount; i++)
        {
            Transform child = slotContainer.GetChild(i);
            Selectable selectable = child.GetComponentInChildren<Selectable>();
            if (selectable == null) continue;

            Vector3 local = slotContainer.InverseTransformPoint(child.position);
            navNodes.Add(new SlotNode { Selectable = selectable, X = local.x, Y = local.y });
        }

        ResetDeleteWorseNavigation();

        if (navNodes.Count == 0)
        {
            LinkEquipSlotNavigation();
            return;
        }

        GroupIntoRows();
        ApplyNavigation();
        LinkEquipSlotNavigation();
    }

    private void ResetDeleteWorseNavigation()
    {
        if (DeleteWorseButton == null) return;

        DeleteWorseButton.navigation = new Navigation { mode = Navigation.Mode.Explicit };
    }

    public bool IsDeleteWorseUsable()
    {
        return DeleteWorseButton != null && DeleteWorseButton.interactable && DeleteWorseButton.gameObject.activeSelf;
    }

    private void LinkEquipSlotNavigation()
    {
        if (!linkEquipSlots) return;

        List<Selectable> equipSelectables = new List<Selectable>();
        foreach (EquipmentSlot slot in equipSlots)
        {
            if (slot == null || slot.Selectable == null || !slot.Selectable.gameObject.activeInHierarchy) continue;
            equipSelectables.Add(slot.Selectable);
        }

        if (IsDeleteWorseUsable()) equipSelectables.Add(DeleteWorseButton);

        if (equipSelectables.Count == 0) return;

        bool panelOnLeft = true;
        if (navNodes.Count > 0)
        {
            float equipX = 0f;
            foreach (Selectable s in equipSelectables) equipX += s.transform.position.x;
            equipX /= equipSelectables.Count;

            float gridX = 0f;
            foreach (SlotNode node in navNodes) gridX += node.Selectable.transform.position.x;
            gridX /= navNodes.Count;

            panelOnLeft = equipX < gridX;
        }

        List<Selectable> gridEdges = new List<Selectable>();
        foreach (List<SlotNode> row in navRows)
        {
            if (row.Count == 0) continue;

            Selectable edge = panelOnLeft ? row[0].Selectable : row[row.Count - 1].Selectable;
            gridEdges.Add(edge);

            Navigation nav = edge.navigation;
            Selectable target = Nearest(edge.transform.position, equipSelectables);
            if (panelOnLeft) nav.selectOnLeft = target;
            else nav.selectOnRight = target;
            edge.navigation = nav;
        }

        Vector2 towardGrid = panelOnLeft ? Vector2.right : Vector2.left;

        foreach (Selectable equip in equipSelectables)
        {
            Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };
            nav.selectOnUp = NearestInDirection(equip, Vector2.up, equipSelectables);
            nav.selectOnDown = NearestInDirection(equip, Vector2.down, equipSelectables);
            nav.selectOnLeft = NearestInDirection(equip, Vector2.left, equipSelectables);
            nav.selectOnRight = NearestInDirection(equip, Vector2.right, equipSelectables);

            if (NearestInDirection(equip, towardGrid, equipSelectables) == null && gridEdges.Count > 0)
            {
                Selectable gridTarget = Nearest(equip.transform.position, gridEdges);
                if (panelOnLeft) nav.selectOnRight = gridTarget;
                else nav.selectOnLeft = gridTarget;
            }

            equip.navigation = nav;
        }
    }

    private static Selectable Nearest(Vector3 position, List<Selectable> pool)
    {
        Selectable best = null;
        float bestDistance = float.MaxValue;

        foreach (Selectable candidate in pool)
        {
            if (candidate == null) continue;
            float distance = ((Vector2)(candidate.transform.position - position)).sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = candidate;
            }
        }

        return best;
    }

    private static Selectable NearestInDirection(Selectable from, Vector2 direction, List<Selectable> pool)
    {
        Vector2 origin = from.transform.position;
        Selectable best = null;
        float bestScore = float.MaxValue;

        foreach (Selectable candidate in pool)
        {
            if (candidate == null || candidate == from) continue;

            Vector2 delta = (Vector2)candidate.transform.position - origin;
            float distance = delta.magnitude;
            if (distance < 0.001f) continue;

            float alignment = Vector2.Dot(delta / distance, direction);
            if (alignment < 0.5f) continue;

            float score = distance / alignment;
            if (score < bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        return best;
    }

    private void GroupIntoRows()
    {
        RectTransform firstSlot = slotContainer.GetChild(0) as RectTransform;
        float rowTolerance = firstSlot != null ? Mathf.Max(1f, firstSlot.rect.height * 0.5f) : 1f;

        navNodes.Sort((a, b) => b.Y.CompareTo(a.Y));

        List<SlotNode> currentRow = null;
        float rowY = 0f;

        foreach (SlotNode node in navNodes)
        {
            if (currentRow == null || Mathf.Abs(node.Y - rowY) > rowTolerance)
            {
                currentRow = new List<SlotNode>();
                navRows.Add(currentRow);
                rowY = node.Y;
            }

            currentRow.Add(node);
        }

        foreach (List<SlotNode> row in navRows)
        {
            row.Sort((a, b) => a.X.CompareTo(b.X));
        }
    }

    private void ApplyNavigation()
    {
        for (int r = 0; r < navRows.Count; r++)
        {
            List<SlotNode> row = navRows[r];

            for (int c = 0; c < row.Count; c++)
            {
                SlotNode node = row[c];
                Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };

                Selectable left = c > 0 ? row[c - 1].Selectable : (wrapNavigation ? row[row.Count - 1].Selectable : null);
                Selectable right = c < row.Count - 1 ? row[c + 1].Selectable : (wrapNavigation ? row[0].Selectable : null);

                int upRow = r > 0 ? r - 1 : (wrapNavigation ? navRows.Count - 1 : -1);
                int downRow = r < navRows.Count - 1 ? r + 1 : (wrapNavigation ? 0 : -1);

                nav.selectOnLeft = Other(node.Selectable, left);
                nav.selectOnRight = Other(node.Selectable, right);
                nav.selectOnUp = upRow >= 0 ? Other(node.Selectable, ClosestInRow(navRows[upRow], node.X)) : null;
                nav.selectOnDown = downRow >= 0 ? Other(node.Selectable, ClosestInRow(navRows[downRow], node.X)) : null;

                node.Selectable.navigation = nav;
            }
        }
    }

    private static Selectable Other(Selectable self, Selectable candidate)
    {
        return candidate != self ? candidate : null;
    }

    private static Selectable ClosestInRow(List<SlotNode> row, float x)
    {
        Selectable best = null;
        float bestDistance = float.MaxValue;

        foreach (SlotNode node in row)
        {
            float distance = Mathf.Abs(node.X - x);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = node.Selectable;
            }
        }

        return best;
    }

    private void ScrollToSlot(int index, bool instant)
    {
        if (scrollRect == null || scrollRect.content == null || index < 0 || index >= slotContainer.childCount) return;

        RectTransform slot = slotContainer.GetChild(index) as RectTransform;
        if (slot == null) return;

        RectTransform viewport = scrollRect.viewport != null ? scrollRect.viewport : (RectTransform)scrollRect.transform;
        RectTransform content = scrollRect.content;

        float viewHeight = viewport.rect.height;
        float scrollable = content.rect.height - viewHeight;
        if (scrollable <= 0f)
        {
            isScrolling = false;
            return;
        }

        Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(content, slot);
        float slotTop = content.rect.yMax - bounds.max.y;
        float slotBottom = content.rect.yMax - bounds.min.y;

        float currentNormalized = isScrolling ? scrollTarget : scrollRect.verticalNormalizedPosition;
        float offset = (1f - currentNormalized) * scrollable;

        if (slotTop - scrollPadding < offset) offset = slotTop - scrollPadding;
        else if (slotBottom + scrollPadding > offset + viewHeight) offset = slotBottom + scrollPadding - viewHeight;

        offset = Mathf.Clamp(offset, 0f, scrollable);
        float target = 1f - offset / scrollable;

        if (instant || scrollSpeed <= 0f)
        {
            scrollRect.StopMovement();
            scrollRect.verticalNormalizedPosition = target;
            isScrolling = false;
        }
        else
        {
            scrollTarget = target;
            isScrolling = true;
        }
    }
}