using UnityEngine;
using UnityEngine.UI;

namespace GameUI
{
    public class PauseWindow : UIWindow
    {
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private Button returnToTitleButton;

        [SerializeField] private ConfirmWindow confirmWindow;

        [SerializeField] private Button settingsButton;
        [SerializeField] private SettingsWindow settingsWindow;

        protected override void Awake()
        {
            base.Awake();

            resumeButton.onClick.AddListener(HandleResumeClicked);
            returnToTitleButton.onClick.AddListener(HandleReturnToTitleClicked);
            quitButton.onClick.AddListener(HandleQuitClicked);
            settingsButton.onClick.AddListener(HandleSettingsClicked);
        }

        private void HandleResumeClicked()
        {
            UISFX.PlayClick();
            Services.Get<IUIService>().Close(this);
        }

        private void HandleReturnToTitleClicked()
        {
            UISFX.PlayClick();
            confirmWindow.Show(
                "Return to the title screen? Unsaved progress will be lost.",
                onConfirmCallback: () =>
                {
                    Services.Get<IUIService>().Close(this);
                    Services.Get<IGameFlowService>().ReturnToTitle();
                }
            );
        }

        private void HandleQuitClicked()
        {
            UISFX.PlayClick();
            confirmWindow.Show(
                "Quit the game? Unsaved progress will be lost.",
                onConfirmCallback: () =>
                {
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
                }
            );
        }

        private void HandleSettingsClicked()
        {
            UISFX.PlayClick();
            Services.Get<IUIService>().Open(settingsWindow);
        }
    }
}