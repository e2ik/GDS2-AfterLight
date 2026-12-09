namespace GameUI
{
    public class DeathWindow : UIWindow
    {
        protected override void OnWindowOpened()
        {
            Services.Get<IUIService>().SuppressCancel = true;
            Services.Get<IMusicService>().SetPaused(true);
        }

        protected override void OnWindowClosed()
        {
            Services.Get<IUIService>().SuppressCancel = false;
            Services.Get<IMusicService>().SetPaused(false);
        }
    }
}