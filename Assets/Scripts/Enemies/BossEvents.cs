namespace Enemies
{
    public readonly struct BossFightStarted
    {
        public readonly BossTrigger Trigger;
        public readonly int Phase;
        public readonly bool HasMusic;

        public BossFightStarted(BossTrigger trigger, int phase, bool hasMusic)
        {
            Trigger = trigger;
            Phase = phase;
            HasMusic = hasMusic;
        }
    }

    public readonly struct BossDamaged
    {
        public readonly BossTrigger Trigger;
        public readonly float HealthFraction;
        public readonly float FullIntensityAtHealth;
        public readonly bool HasMusic;

        public BossDamaged(BossTrigger trigger, float healthFraction, float fullIntensityAtHealth, bool hasMusic)
        {
            Trigger = trigger;
            HealthFraction = healthFraction;
            FullIntensityAtHealth = fullIntensityAtHealth;
            HasMusic = hasMusic;
        }
    }

    public readonly struct BossPhaseChanged
    {
        public readonly BossTrigger Trigger;
        public readonly int Phase;
        public readonly bool HasMusic;
        public readonly bool AfterDialogue;

        public BossPhaseChanged(BossTrigger trigger, int phase, bool hasMusic, bool afterDialogue)
        {
            Trigger = trigger;
            Phase = phase;
            HasMusic = hasMusic;
            AfterDialogue = afterDialogue;
        }
    }

    public readonly struct BossDialogueStarted
    {
        public readonly BossTrigger Trigger;
        public readonly bool HasMusic;

        public BossDialogueStarted(BossTrigger trigger, bool hasMusic)
        {
            Trigger = trigger;
            HasMusic = hasMusic;
        }
    }

    public readonly struct BossFightEnded
    {
        public readonly BossTrigger Trigger;
        public readonly bool HasMusic;

        public BossFightEnded(BossTrigger trigger, bool hasMusic)
        {
            Trigger = trigger;
            HasMusic = hasMusic;
        }
    }

    public readonly struct BossFightAborted
    {
        public readonly BossTrigger Trigger;

        public BossFightAborted(BossTrigger trigger)
        {
            Trigger = trigger;
        }
    }

    public readonly struct BossEngagementChanged
    {
        public readonly bool AnyBossEngaged;

        public BossEngagementChanged(bool anyBossEngaged)
        {
            AnyBossEngaged = anyBossEngaged;
        }
    }
}
