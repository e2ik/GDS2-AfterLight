using System;
using System.Collections;
using System.Collections.Generic;
using Enemies.Cutscene;
using FMODUnity;
using Tutorial;
using UnityEngine;

namespace Enemies
{
    [RequireComponent(typeof(Collider2D))]
    public class BossTrigger : MonoBehaviour
    {
        [SerializeField] private DialogueData introDialogue;
        [SerializeField] private DialogueData deathDialogue;
        [SerializeField] private PrefabSpawner bossSpawner;
        [SerializeField] private BossBounds arenaBounds;
        [SerializeField] private GameObject arenaColliders;
        [SerializeField] private string playerTag = "Player";
        [SerializeField] private string bossID = "boss_intro_unique_id";
        [SerializeField] private string bossName = "";
        [SerializeField] private GameObject requiredGround;

        [Header("Prerequisite")]
        [SerializeField] private string requiredBossID = "";

        [Header("Cutscens")]
        [SerializeField] private string introCutscene = "";
        [SerializeField] private string deathCutscene = "";
        [SerializeField, Min(0f)] private float cutsceneFadeOutDuration = 1f;
        [SerializeField, Min(0f)] private float cutsceneFadeInDuration = 1f;

        [Header("Phases")]
        [SerializeField, Min(1)] private int phaseCount = 1;
        [SerializeField] private DialogueData phaseTransitionDialogue;
        [SerializeField] private EventReference phaseTransitionSFX;
        [SerializeField, Min(0f)] private float transitionBeat = 0.6f;
        [SerializeField, Min(0.1f)] private float refillDuration = 2.5f;
        [SerializeField, Min(0f)] private float resumeDelay = 0.5f;

        [Header("Rematch")]
        [SerializeField] private bool rematchPlaysDeathDialogue = false;
        [SerializeField] private bool rematchPlaysPhaseDialogue = false;
        [SerializeField] private bool rematchLocksArena = true;
        [SerializeField] private bool rematchPlaysBossMusic = true;
        [SerializeField] private bool rematchShowsHealthBar = true;

        [Header("Camera")]
        [SerializeField] private bool lockCameraToArena = true;

        [Header("End Credits")]
        [SerializeField] private bool playEndCreditsOnDefeat = false;
        [SerializeField] private bool endCreditsOnRematch = false;
        [SerializeField, Min(0f)] private float endCreditsDelay = 1.5f;
        private bool endCreditsPending;
        private bool endCreditsStarted;
        private bool ShouldPlayEndCredits => playEndCreditsOnDefeat && !rushFight && (!isRematch || endCreditsOnRematch);

        [Header("Background")]
        [SerializeField] private List<ParallaxBackground.LayerColor> engagedLayerColors = new List<ParallaxBackground.LayerColor>();
        [SerializeField, Min(0f)] private float backgroundBlendTime = 3f;
        [SerializeField] private SpriteRenderer[] fadeWithBackground;

        [Header("Music")]
        [SerializeField] private EventReference bossMusicEvent;
        [SerializeField] private string musicPhaseParameter;
        [SerializeField] private string[] phaseMusicLabels;
        [SerializeField, Range(0f, 0.9f)] private float[] phaseFullIntensityHealths = {0};

        [Header("Rematch Interactable")]
        [SerializeField] private bool useRematchInteractable = false;
        [SerializeField] private BossRematch rematchInteractable;

        [Header("Speech Bubble")]
        [SerializeField] private bool thoughtAfterCutscene;
        [SerializeField] private SpeechLine[] thoughtLines;
        [SerializeField] private float thoughtDuration;

        [System.Serializable]
        public struct SpeechLine
        {
            [TextArea(2, 4)]
            public string text;
            public DialogueEffect effect;
        }

        private bool hasTriggered;
        private bool bossDefeated;
        private GameObject defeatedBossObject;
        private bool isRematch;
        private Collider2D playerInside;
        private bool introRunning;
        private bool rushFight;
        private bool rushStarting;
        private bool rushOffered;

        private static int engagedTriggerCount;
        public static bool AnyBossEngaged => engagedTriggerCount > 0;
        private static int introTriggerCount;
        public static bool AnyBossIntroRunning => introTriggerCount > 0;

        private static readonly Dictionary<string, BossTrigger> registry = new Dictionary<string, BossTrigger>();

        public static bool TryGet(string id, out BossTrigger trigger) =>
            registry.TryGetValue(id, out trigger) && trigger != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() => registry.Clear();

        public BossFightPresentation Presentation { get; private set; }
        public BossRushController Rush { get; private set; }
        public EventBus Bus => Services.TryGet(out EventBus bus) ? bus : null;
        public PrefabSpawner BossSpawner => bossSpawner;
        public string BossID => bossID;
        public string BossName => bossName;
        public BossBounds ArenaBounds => arenaBounds;
        public GameObject ArenaColliders => arenaColliders;
        public bool LockCameraToArena => lockCameraToArena;
        public int PhaseCount => phaseCount;
        public DialogueData PhaseTransitionDialogue => phaseTransitionDialogue;
        public EventReference PhaseTransitionSFX => phaseTransitionSFX;
        public float TransitionBeat => transitionBeat;
        public float RefillDuration => refillDuration;
        public float ResumeDelay => resumeDelay;
        public DialogueData DeathDialogue => deathDialogue;
        public string DeathCutscene => deathCutscene;
        public float CutsceneFadeOutDuration => cutsceneFadeOutDuration;
        public float CutsceneFadeInDuration => cutsceneFadeInDuration;
        public bool ShouldPlayEndCreditsPublic => ShouldPlayEndCredits;
        public float EndCreditsDelay => endCreditsDelay;
        public bool ThoughtAfterCutscene => thoughtAfterCutscene;
        public SpeechLine[] ThoughtLines => thoughtLines;
        public float ThoughtDuration => thoughtDuration;
        public List<ParallaxBackground.LayerColor> EngagedLayerColors => engagedLayerColors;
        public float BackgroundBlendTime => backgroundBlendTime;
        public SpriteRenderer[] FadeWithBackground => fadeWithBackground;
        public EventReference BossMusicEvent => bossMusicEvent;
        public string MusicPhaseParameter => musicPhaseParameter;
        public string[] PhaseMusicLabels => phaseMusicLabels;
        public float[] PhaseFullIntensityHealths => phaseFullIntensityHealths;
        public bool UseRematchInteractable => useRematchInteractable;
        public BossRematch RematchInteractable => rematchInteractable;
        public bool RushFight => rushFight;
        public bool RushStarting => rushStarting;
        public bool RushOffered => rushOffered;
        public string DefeatedFlag => DefeatedFlagFor(bossID);
        public bool BossDefeated => bossDefeated;
        public bool CanOfferRush => rematchInteractable != null;

        private void Awake()
        {
            Presentation = new BossFightPresentation(this);
            Rush = new BossRushController(this);

            if (arenaColliders != null) arenaColliders.SetActive(false);
            Presentation.SetFadeAlpha(0f);
            if (rematchInteractable != null) rematchInteractable.SetOwner(this);
            UpdateRematchInteractable();
        }

        private void OnEnable()
        {
            registry[bossID] = this;
            if (Bus != null) Bus.Subscribe<RespawnStarted>(HandleRespawnStarted);
        }

        private void OnDisable()
        {
            if (registry.TryGetValue(bossID, out BossTrigger current) && current == this)
                registry.Remove(bossID);

            rushFight = false;
            rushStarting = false;
            rushOffered = false;

            BlockPlayerDamage(false);
            SetIntroRunning(false);
            if (Bus != null) Bus.Unsubscribe<RespawnStarted>(HandleRespawnStarted);
            if (Presentation != null && Presentation.ActiveBoss != null) Disengage();
        }

        private void Update()
        {
            if (Presentation == null) return;
            Presentation.Update();
            UpdateRematchInteractable();
            if (playerInside != null && Presentation.ActiveBoss == null) TryStart(playerInside);

            if (Presentation.ActiveBoss == null || Presentation.DeathSequenceRunning) return;

            bool bossGone = !Presentation.ActiveBoss.isActiveAndEnabled;
            if (bossGone || Presentation.EngagedPlayer == null) Disengage();
        }

        private void HandleRespawnStarted(RespawnStarted evt)
        {
            if (Presentation.ActiveBoss != null) Disengage();
        }

        private bool IsOnRequiredGround(Player player)
        {
            if (requiredGround == null) return true;
            if (player == null || player.Controller == null) return false;

            Collider2D ground = player.Controller.GroundCollider;
            return ground != null && ground.transform.IsChildOf(requiredGround.transform);
        }

        private void UpdateRematchInteractable()
        {
            Rush.UpdateRematchInteractable();
        }

        public bool BossPresent()
        {
            GameObject boss = bossSpawner != null ? bossSpawner.SpawnedEnemy : null;
            if (boss == null || !boss.activeInHierarchy) return false;

            EnemyHealth health = boss.GetComponentInChildren<EnemyHealth>();
            return health == null || health.CurrentHealth > 0;
        }

        public bool RequestRematch()
        {
            if (BossRushManager.IsActive)
            {
                if (!rushOffered)
                    return false;

                Player rushPlayer = GameManager.Instance != null ? GameManager.Instance.Player : null;

                if (rushPlayer == null || !Rush.StartFight(rushPlayer))
                    return false;

                rushOffered = false;
                UpdateRematchInteractable();
                return true;
            }

            if (bossSpawner == null || Presentation.ActiveBoss != null || Presentation.DeathSequenceRunning || BossPresent()) return false;

            bossSpawner.ForceRespawn();
            UpdateRematchInteractable();
            return true;
        }

        private void Disengage()
        {
            Presentation.ReleaseCamera();
            Presentation.SetDoorsLocked(false);
            BossHealthBarUI.Instance?.Hide();

            if (Bus != null) Bus.Publish(new BossFightAborted(this));

            Presentation.Cleanup();
            hasTriggered = false;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.CompareTag(playerTag)) playerInside = other;
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other == playerInside) playerInside = null;
        }

        private void TryStart(Collider2D other)
        {
            if (BossRushManager.IsActive)
                return;

            if (!other.enabled || !other.gameObject.activeInHierarchy)
            {
                playerInside = null;
                return;
            }

            if (Presentation.ActiveBoss != null) return;
            if (hasTriggered && !bossDefeated) return;
            if (!PrerequisiteMet) return;
            if (bossDefeated && !HasFreshBoss()) return;

            Player player = other.GetComponentInParent<Player>();
            if (player == null || !IsOnRequiredGround(player)) return;

            if (bossDefeated)
            {
                if (!HasFreshBoss()) return;

                bossDefeated = false;
                hasTriggered = false;
                defeatedBossObject = null;
                isRematch = true;
            }

            if (IsStoryFlagSet(bossID))
            {
                TriggerBossFight(player);
                return;
            }

            IDialogueService dialogue = null;
            if (!Services.TryGet(out dialogue) || !dialogue.IsAvailable)
            {
                Debug.LogWarning("[BossTrigger] DialogueManager not found");
                return;
            }

            hasTriggered = true;
            if (Services.TryGet(out ISaveService saves) && saves.IsAvailable)
                saves.SetStoryFlag(bossID);

            if (!isRematch || rematchLocksArena) Presentation.LockCamera();

            Rigidbody2D rb = player.GetComponent<Rigidbody2D>();

            if (rb != null)
                rb.linearVelocity = Vector2.zero;

            ClearTutorials(player);
            SetIntroRunning(true);
            dialogue.StartDialogue(introDialogue, player);

            if (dialogue.IsDialogueActive)
            {
                StartCoroutine(WaitForDialogueEnd(player));
            }
            else
            {
                SetIntroRunning(false);
                hasTriggered = false;
                Presentation.ReleaseCamera();
            }
        }

        private static void ClearTutorials(Player player)
        {
            Tutorial.TutorialDirector.Instance?.AbortActiveSequence();
            if (player != null) Tutorial.TutorialSpeechBubblePool.Instance?.Hide(player.transform);
        }

        private void SetIntroRunning(bool running)
        {
            if (running == introRunning) return;
            introRunning = running;
            BlockPlayerDamage(running);
            introTriggerCount = Mathf.Max(0, introTriggerCount + (running ? 1 : -1));
        }

        private bool HasFreshBoss()
        {
            if (Presentation.DeathSequenceRunning || bossSpawner == null) return false;

            GameObject spawned = bossSpawner.SpawnedEnemy;
            return spawned != null && spawned.activeInHierarchy && spawned != defeatedBossObject;
        }

        private IEnumerator WaitForDialogueEnd(Player player)
        {
            IDialogueService dialogue = Services.Get<IDialogueService>();
            yield return new WaitUntil(() => !dialogue.IsDialogueActive);

            yield return Presentation.PlayCutscene(introCutscene, player);

            TriggerBossFight(player);
        }

        public static string DefeatedFlagFor(string id) => id + "_defeated";

        public static bool IsStoryFlagSet(string flag)
        {
            if (!Services.TryGet(out ISaveService saves)) return false;
            return saves.IsAvailable && saves.HasStoryFlag(flag);
        }

        private bool PrerequisiteMet => string.IsNullOrEmpty(requiredBossID) || IsStoryFlagSet(DefeatedFlagFor(requiredBossID));

        private void TriggerBossFight(Player player)
        {
            if (IsStoryFlagSet(DefeatedFlag)) isRematch = true;

            Enemy bossEnemy = bossSpawner != null ? bossSpawner.SpawnedEnemy?.GetComponent<Enemy>() : null;

            SetIntroRunning(false);

            if (bossEnemy != null)
            {
                ClearTutorials(player);

                bossEnemy.SetBossBounds(arenaBounds);
                bossEnemy.Context.Health.SetEngaged(true);
                bossEnemy.TriggerLockOn(player.transform);

                bool playMusic = rushFight || !isRematch || rematchPlaysBossMusic;
                bool showHealthBar = rushFight || !isRematch || rematchShowsHealthBar;
                bool lockArena = rushFight || !isRematch || rematchLocksArena;
                bool playDeathDialogue = !rushFight && (!isRematch || rematchPlaysDeathDialogue);
                bool playPhaseDialogue = !rushFight && (!isRematch || rematchPlaysPhaseDialogue);

                if (Bus != null) Bus.Publish(new BossFightStarted(this, bossEnemy.Phase, playMusic));
                if (showHealthBar) BossHealthBarUI.Instance?.Initialize(bossEnemy.Context.Health.CurrentHealth, bossEnemy.Context.Health.MaxHealth, bossName);

                Presentation.Attach(bossEnemy, player, playMusic, showHealthBar, lockArena, playDeathDialogue, playPhaseDialogue);
            }
            else
            {
                if (bossSpawner != null && bossSpawner.IsDefeated)
                {
                    bossDefeated = true;
                }
                else
                {
                    Debug.LogWarning("[BossTrigger] No spawned boss Enemy found to trigger lock-on");
                }
            }
        }

        public void MarkDefeated(GameObject bossObject, bool playMusic)
        {
            bossDefeated = true;
            hasTriggered = false;
            defeatedBossObject = bossObject;
            if (Services.TryGet(out ISaveService saves) && saves.IsAvailable && !rushFight) saves.SetStoryFlag(DefeatedFlag);
            if (rushFight)
                BossRushManager.Instance?.HandleBossDefeated(bossID);
            else
                Rush.Offer();
        }

        public void PrepareRushArena() => Rush.PrepareRushArena();
        public void OfferRushFight() => Rush.Offer();
        public bool StartRushFight(Player player) => Rush.StartFight(player);
        public void EndRush() => Rush.End();

        internal void TriggerBossFightFromRush(Player player) => TriggerBossFight(player);

        public void SetEndCreditsPending(bool pending) => endCreditsPending = pending;
        public bool EndCreditsPending => endCreditsPending;
        public void MarkEndCreditsStarted() => endCreditsStarted = true;
        public bool EndCreditsStarted => endCreditsStarted;
        public void SetRushFight(bool value) => rushFight = value;
        public void SetRushStarting(bool value) => rushStarting = value;
        public void SetRushOffered(bool value) => rushOffered = value;
        public void SetBossDefeated(bool value) => bossDefeated = value;
        public void SetHasTriggered(bool value) => hasTriggered = value;
        public void SetDefeatedBossObject(GameObject go) => defeatedBossObject = go;
        public void SetIsRematch(bool value) => isRematch = value;

        public void BlockPlayerDamage(bool block)
        {
            Player p = GameManager.Instance != null ? GameManager.Instance.Player : null;

            if (p != null && p.Stats != null)
                p.Stats.SetDamageBlocked(this, block);
        }

        public bool TryGetPhaseMusicLabel(int phase, out string parameter, out string label) =>
            Presentation.TryGetPhaseMusicLabel(phase, out parameter, out label);

        public Coroutine Run(IEnumerator routine) => StartCoroutine(routine);
        public void Stop(Coroutine routine) => StopCoroutine(routine);

        internal static void AdjustEngagedCount(int delta) => engagedTriggerCount = Mathf.Max(0, engagedTriggerCount + delta);
    }
}