using GameUI;

public interface IUIService
{
    bool HasOpenWindows { get; }
    bool IsInputLocked { get; }
    bool SuppressCancel { get; set; }
    bool IsTopmost(UIWindow window);
    void Open(UIWindow window);
    void Close(UIWindow window);
    void CloseTopmost();
    void CloseAll();
}