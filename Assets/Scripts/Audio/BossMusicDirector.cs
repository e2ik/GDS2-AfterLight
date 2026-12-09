using Enemies;

public sealed class BossMusicDirector
{
    private static IMusicService Music => Services.Get<IMusicService>();

    public BossMusicDirector(EventBus events)
    {
        events.Subscribe<BossFightStarted>(OnFightStarted);
        events.Subscribe<BossDamaged>(OnDamaged);
        events.Subscribe<BossPhaseChanged>(OnPhaseChanged);
        events.Subscribe<BossDialogueStarted>(OnDialogueStarted);
        events.Subscribe<BossFightEnded>(OnFightEnded);
        events.Subscribe<BossFightAborted>(OnFightAborted);
    }

    private static void OnFightStarted(BossFightStarted e)
    {
        if (!e.HasMusic) return;

        Music.ClearLocalParameters();
        ApplyPhaseLabel(e.Trigger, e.Phase);
        Music.SwitchMusic(e.Trigger.BossMusicEvent, isBossMusic: true);
    }

    private static void OnDamaged(BossDamaged e)
    {
        if (!e.HasMusic) return;

        Music.SetBossIntensity(e.HealthFraction, e.FullIntensityAtHealth);
    }

    private static void OnPhaseChanged(BossPhaseChanged e)
    {
        if (!e.HasMusic) return;

        ApplyPhaseLabel(e.Trigger, e.Phase);

        if (e.AfterDialogue)
            Music.SwitchMusic(e.Trigger.BossMusicEvent, isBossMusic: true);
        else
            Music.PlayMusic(e.Trigger.BossMusicEvent);

        Music.SetBossIntensity(1f);
    }

    private static void OnDialogueStarted(BossDialogueStarted e)
    {
        if (!e.HasMusic) return;

        Music.ExitBossMusicToPrevious();
    }

    private static void OnFightEnded(BossFightEnded e)
    {
        if (!e.HasMusic) return;

        Music.ExitBossMusicToPrevious();
    }

    private static void OnFightAborted(BossFightAborted e)
    {
        if (!Music.IsBossMusicActive) return;

        Music.ExitBossMusicToPrevious();
    }

    private static void ApplyPhaseLabel(BossTrigger trigger, int phase)
    {
        if (trigger.TryGetPhaseMusicLabel(phase, out string parameter, out string label))
            Music.SetLocalParameterLabel(parameter, label);
    }
}
