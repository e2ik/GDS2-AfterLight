using System.Collections.Generic;
using System.Text;

// Single declared composition root: the ordered service wiring both the game and the editor test rig share.
public static class ServiceComposition
{
    // Order matters: EventBus first (everything subscribes to it), then core services, then null seeds.
    public static void Compose()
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

    // Readable snapshot of what is registered, for debugging the wiring.
    public static string Describe()
    {
        var sb = new StringBuilder();
        foreach (var entry in Services.GetSnapshot())
            sb.AppendLine($"{entry.ServiceType.Name} -> {entry.Instance?.GetType().Name ?? "null"}");
        return sb.ToString();
    }
}