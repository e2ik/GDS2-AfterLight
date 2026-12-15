using GameUI;

public interface IUIService
{
    bool HasOpenWindows { get; }
    bool IsInputLocked { get; }
    bool SuppressCancel { get; set; }
    bool IsTopmost(UIWindow window);
    void Open(UIWindow window);
    void Open<T>() where T : UIWindow;
    T Get<T>() where T : UIWindow;
    void Close(UIWindow window);
    void CloseTopmost();
    void CloseAll();

    void Toggle<T>() where T : UIWindow;
}