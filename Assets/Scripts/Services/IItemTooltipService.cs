using UnityEngine;

public interface IItemTooltipService
{
    bool IsActiveInHierarchy { get; }
    RectTransform RootRect { get; }

    void ShowTooltipAnchored(string title, string description, RectTransform tooltipOwner, TooltipAnchorSettings settings, RectTransform anchorRect = null, TooltipActions actions = null);

    void HideTooltip();
    void HideTooltip(RectTransform requester);
}