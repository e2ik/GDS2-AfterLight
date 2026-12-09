using UnityEngine;
using UnityEngine.InputSystem;

namespace GameUI
{
    public class UIGlobalInput : MonoBehaviour
    {
        public static UIGlobalInput Instance { get; private set; }

        [SerializeField] private InputActionReference cancelAction;
        [SerializeField] private InputActionReference menuAction;
        [SerializeField] private PauseWindow pauseWindow;

        [Tooltip("If a window is open, should the menu button close everything instead of doing nothing?")]
        [SerializeField] private bool menuClosesOpenWindows = true;

        private bool cancelRequested;
        private bool menuRequested;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnEnable()
        {
            cancelAction.action.Enable();
            cancelAction.action.performed += HandleCancel;

            menuAction.action.Enable();
            menuAction.action.performed += HandleMenu;
        }

        private void OnDisable()
        {
            cancelAction.action.performed -= HandleCancel;
            menuAction.action.performed -= HandleMenu;
        }

        private void HandleCancel(InputAction.CallbackContext context)
        {
            if (Services.TryGet(out IUIService ui) && ui.SuppressCancel) { return; }
            cancelRequested = true;
        }

        private void HandleMenu(InputAction.CallbackContext context)
        {
            if (Services.TryGet(out IUIService ui) && ui.SuppressCancel) { return; }
            menuRequested = true;
        }

        private void LateUpdate()
        {
            if (!cancelRequested && !menuRequested) { return; }

            bool cancel = cancelRequested;
            bool menu = menuRequested;
            cancelRequested = false;
            menuRequested = false;

            IUIService manager;
            if (!Services.TryGet(out manager)) { return; }

            if (manager.HasOpenWindows)
            {
                if (menu && menuClosesOpenWindows)
                {
                    manager.CloseAll();
                }
                else if (cancel)
                {
                    manager.CloseTopmost();
                }
            }
            else if (menu)
            {
                manager.Open(pauseWindow);
            }
        }

        public void ToggleWindow(UIWindow window)
        {
            if (window.IsOpen)
            {
                Services.Get<IUIService>().Close(window);
            }
            else if (!Services.Get<IUIService>().HasOpenWindows)
            {
                Services.Get<IUIService>().Open(window);
            }
        }

        public void SetCancelSuppressed(bool suppressed)
        {
            if (suppressed) cancelAction.action.Disable();
            else cancelAction.action.Enable();
        }
    }
}