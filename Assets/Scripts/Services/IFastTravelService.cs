using UnityEngine;

public interface IFastTravelService
{
    bool HasLastVisitedNode { get; }
    bool IsTravelling { get; }
    event System.Action OnFastTravelComplete;
    void SetLastInteractedNode(FastTravelNodeSO node);
    void ClearLastVisitedNode();
    void TravelTo(FastTravelNodeSO node, bool recordProgress = true);
    void CancelTravel();
    void RespawnAtLastFastTravel();
    Transform FindAnchorTransform(string anchorID);
}