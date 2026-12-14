public interface IMapService
{
    bool IsMapOpen { get; }
    void OpenMap(FastTravelNodeSO originNode);
    void CloseMap();
}