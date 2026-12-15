using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameUI
{
    public class UIManager : MonoBehaviour, IUIService
    {
        [SerializeField] private InputActionAsset actionAsset;

        private readonly Stack<UIWindow> openWindows = new Stack<UIWindow>();
        private readonly List<UIWindowAnimator> closingAnimators = new List<UIWindowAnimator>();
        private Coroutine releaseRoutine;
        private InteractionManager blockedInteraction;

        public bool HasOpenWindows => openWindows.Count > 0;
        public bool IsInputLocked => HasOpenWindows || releaseRoutine != null;
        private bool suppressCancel;
        public bool SuppressCancel
        {
            get => suppressCancel;
            set
            {
                suppressCancel = value;
                UIGlobalInput.Instance?.SetCancelSuppressed(value);
            }
        }

        private static UIManager live;

        private void Awake()
        {
            if (live != null && live != this)
            {
                Destroy(gameObject);
                return;
            }
            live = this;

            Services.Register<IUIService>(this);

            InputRebindSaver.Load(actionAsset);
        }

        private void OnDestroy()
        {
            if (live == this) live = null;
            Services.Unregister<IUIService>(this);
        }

        public bool IsTopmost(UIWindow window) => openWindows.Count > 0 && openWindows.Peek() == window;

        public void Open(UIWindow window)
        {
            if (window == null || window.IsOpen) { return; }

            bool wasEmpty = openWindows.Count == 0;

            if (!wasEmpty)
            {
                openWindows.Peek().SetInteractable(false);
            }

            openWindows.Push(window);
            window.transform.SetAsLastSibling();
            window.HandleOpened();
            UISFX.PlayOpen();

            if (wasEmpty)
            {
                CancelRelease();
                Time.timeScale = window.BlocksPlayerInput ? 0f : 1f;
                BlockPlayerInteraction();

                if (window.BlocksPlayerInput)
                {
                    Services.Get<IMusicService>().SetPaused(true);
                }
            }
        }

        public void Open<T>() where T : UIWindow
        {
            T window = FindFirstObjectByType<T>(FindObjectsInactive.Include);
            if (window != null) Open(window);
        }

        public T Get<T>() where T : UIWindow
        {
            return FindFirstObjectByType<T>(FindObjectsInactive.Include);
        }

        public void Close(UIWindow window)
        {
            if (window == null || !window.IsOpen) { return; }
            if (!window.CanClose) { return; }

            if (openWindows.Count == 0 || openWindows.Peek() != window)
            {
                Debug.LogWarning($"[UIManager] Tried to close '{window.name}' but it isn't on top of the stack.");
                return;
            }

            openWindows.Pop();
            window.HandleClosed();
            UISFX.PlayClose();

            if (openWindows.Count == 0)
            {
                TrackClosing(window);
                ReleasePlayer();
            }
            else
            {
                UIWindow newTop = openWindows.Peek();
                newTop.SetInteractable(true);
                newTop.Reselect();
            }
        }

        public void CloseTopmost()
        {
            if (openWindows.Count > 0) { Close(openWindows.Peek()); }
        }
        public void Toggle<T>() where T : UIWindow
        {
            T window = FindFirstObjectByType<T>(FindObjectsInactive.Include);
            if (window == null || UIGlobalInput.Instance == null) return;
            if (HasOpenWindows && InputManager.IsUsingGamepad) return;
            UIGlobalInput.Instance.ToggleWindow(window);
        }

        public void CloseAll()
        {
            if (openWindows.Count == 0) { return; }

            bool closedAny = false;
            while (openWindows.Count > 0)
            {
                if (!openWindows.Peek().CanClose) { break; }

                UIWindow window = openWindows.Pop();
                window.HandleClosed();
                TrackClosing(window);
                closedAny = true;
            }

            if (!closedAny) { return; }

            UISFX.PlayClose();

            if (openWindows.Count == 0)
            {
                ReleasePlayer();
            }
            else
            {
                UIWindow newTop = openWindows.Peek();
                newTop.SetInteractable(true);
                newTop.Reselect();
            }
        }

        private void TrackClosing(UIWindow window)
        {
            var animator = window.GetComponentInChildren<UIWindowAnimator>(true);
            if (animator != null) { closingAnimators.Add(animator); }
        }

        private bool AnyClosing()
        {
            foreach (var animator in closingAnimators)
            {
                if (animator != null && animator.IsAnimating) { return true; }
            }
            return false;
        }

        private void ReleasePlayer()
        {
            if (releaseRoutine != null) { return; }

            if (!AnyClosing())
            {
                FinishRelease();
                return;
            }

            releaseRoutine = StartCoroutine(ReleasePlayerRoutine());
        }

        private IEnumerator ReleasePlayerRoutine()
        {
            Services.Get<IMusicService>().SetPaused(false);
            while (AnyClosing()) { yield return null; }
            FinishRelease();
        }

        private void FinishRelease()
        {
            releaseRoutine = null;
            closingAnimators.Clear();
            Time.timeScale = 1f;
            UnblockPlayerInteraction();
        }

        private void CancelRelease()
        {
            closingAnimators.Clear();
            if (releaseRoutine == null) { return; }
            StopCoroutine(releaseRoutine);
            releaseRoutine = null;
        }

        private void BlockPlayerInteraction()
        {
            if (blockedInteraction != null) { return; }

            Player player = Services.Get<IPlayerService>().Current;
            if (player == null || player.InteractionManager == null) { return; }

            blockedInteraction = player.InteractionManager;
            blockedInteraction.SetInteractionBlocked(true);
        }

        private void UnblockPlayerInteraction()
        {
            if (blockedInteraction != null)
            {
                blockedInteraction.SetInteractionBlocked(false);
            }

            blockedInteraction = null;
        }
    }
}