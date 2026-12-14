using UnityEngine;

public static class GameBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetServices()
    {
        Services.Reset();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Compose()
    {
        if (Services.TryGet<EventBus>(out _)) return;

        var events = new EventBus();
        Services.Register(events);
        Services.Register<IPlayerService>(new PlayerService(events));
        Services.Register<ICameraService>(new CameraService(events));
        Services.Register<IMusicService>(NullMusicService.Instance);
        Services.Register<IFadeService>(NullFadeService.Instance);
        Services.Register<IDialogueService>(NullDialogueService.Instance);
        Services.Register<ISaveService>(NullSaveService.Instance);
        Services.Register<IInventoryService>(NullInventoryService.Instance);
        Services.Register<IEquipmentService>(NullEquipmentService.Instance);
        Services.Register<ICharacterStats>(NullCharacterStats.Instance);
        Services.Register(new BossMusicDirector(events));
    }
}
