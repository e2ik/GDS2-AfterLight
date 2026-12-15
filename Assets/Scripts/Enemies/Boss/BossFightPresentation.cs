using System;
using System.Collections;
using Enemies.Cutscene;
using FMODUnity;
using Tutorial;
using UnityEngine;

namespace Enemies
{
    // Fight presentation for one BossTrigger: camera, doors, background, cutscenes,
    // phase/death sequences, credits, speech bubbles, health bar and music.
    // Plain class owned by BossTrigger; coroutines are run by the owner.
    public class BossFightPresentation
    {
        private readonly BossTrigger owner;

        public BossFightPresentation(BossTrigger owner)
        {
            this.owner = owner;
        }

        public Enemy ActiveBoss { get; private set; }
        public Transform EngagedPlayer { get; private set; }
        public bool DeathSequenceRunning { get; private set; }

        private bool cameraLocked;
        private CameraFollow2D lockedCamera;
        private bool doorsLockedByThis;
        private PlayerStats engagedStats;

        private Action<int, int, bool> onBossDamaged;
        private Action onBossDeath;
        private Action onHealthDepleted;

        private bool backgroundOverridden;
        private bool backgroundFadedIn;
        private Coroutine backgroundFadeRoutine;
        private float backgroundFade;
        private float starsStartTime = float.PositiveInfinity;
        private MaterialPropertyBlock fadeBlock;
        private static readonly int UseCustomTimeId = Shader.PropertyToID("_UseCustomTime");
        private static readonly int CustomTimeId = Shader.PropertyToID("_CustomTime");

        public void Attach(Enemy bossEnemy, Player player, bool playMusic, bool showHealthBar, bool lockArena,
            bool playDeathDialogue, bool playPhaseDialogue)
        {
            ActiveBoss = bossEnemy;
            EngagedPlayer = player.transform;
            SetEngagedBackground(true);

            engagedStats = player.Stats;
            if (engagedStats != null) engagedStats.OnDied += HandlePlayerDied;

            if (lockArena)
            {
                LockCamera();
                SetDoorsLocked(true);
            }

            if (playDeathDialogue || owner.PhaseCount > 1)
            {
                bossEnemy.Context.Health.DeferDeath = true;

                onHealthDepleted = () => HandleHealthDepleted(bossEnemy, player, playMusic, showHealthBar,
                    playDeathDialogue, playPhaseDialogue);

                bossEnemy.Context.Health.OnHealthDepleted += onHealthDepleted;
            }

            onBossDamaged = (amount, currentHealth, isCrit) =>
            {
                owner.Bus?.Publish(new BossDamaged(owner, (float)currentHealth / bossEnemy.Context.Health.MaxHealth,
                    playMusic ? owner.PhaseFullIntensityHealths[owner.PhaseCount - 1] : 0f, playMusic));
                if (showHealthBar) BossHealthBarUI.Instance?.SetHealth(currentHealth, bossEnemy.Context.Health.MaxHealth);
            };

            GameObject bossObject = bossEnemy.gameObject;
            onBossDeath = () =>
            {
                owner.MarkDefeated(bossObject, playMusic);
                ReleaseCamera();
                SetDoorsLocked(false);

                owner.Bus?.Publish(new BossFightEnded(owner, playMusic));

                BossHealthBarUI.Instance?.Hide();
                Cleanup();

                if (owner.ShouldPlayEndCreditsPublic && !owner.EndCreditsPending)
                {
                    owner.SetEndCreditsPending(true);
                    StartEndCredits(owner.EndCreditsDelay);
                }
            };

            bossEnemy.Context.Health.OnDamaged += onBossDamaged;
            bossEnemy.Context.Health.OnDeath += onBossDeath;
        }

        public void Update()
        {
            UpdateFadeTime();
        }

        public void HandlePlayerDied()
        {
            ReleaseCamera();
            SetEngagedBackground(false);
            SetDoorsLocked(false);
        }

        private void HandleHealthDepleted(Enemy boss, Player player, bool playMusic, bool showHealthBar,
            bool playDeathDialogue, bool playPhaseDialogue)
        {
            if (boss.Phase < owner.PhaseCount)
            {
                owner.Run(PlayPhaseTransition(boss, player, playMusic, showHealthBar, playPhaseDialogue));
                return;
            }

            if (!playDeathDialogue)
            {
                boss.Context.Health.FinalizeDeath();
                return;
            }

            owner.Bus?.Publish(new BossDialogueStarted(owner, playMusic));

            owner.SetEndCreditsPending(owner.ShouldPlayEndCreditsPublic);
            owner.Run(PlayDeathDialogueThenFinalize(boss, player));
        }

        public IEnumerator PlayPhaseTransition(Enemy boss, Player player, bool playMusic, bool showHealthBar,
            bool playDialogue)
        {
            EnemyHealth health = boss.Context.Health;

            boss.FreezeForPhaseTransition();
            player.Controller.FreezeMovement(true);
            owner.BlockPlayerDamage(true);

            bool dialoguePlayed = false;

            try
            {
                yield return new WaitForSeconds(owner.TransitionBeat);

                if (ActiveBoss != boss)
                    yield break;

                if (playDialogue && owner.PhaseTransitionDialogue != null && Services.TryGet(out IDialogueService dialogue) && dialogue.IsAvailable)
                {
                    dialogue.StartDialogue(owner.PhaseTransitionDialogue, player);

                    if (dialogue.IsDialogueActive)
                    {
                        dialoguePlayed = true;

                        owner.Bus?.Publish(new BossDialogueStarted(owner, playMusic));

                        yield return new WaitUntil(() => !dialogue.IsDialogueActive);
                    }
                }

                if (ActiveBoss != boss)
                    yield break;

                yield return new WaitForSeconds(owner.TransitionBeat);

                if (ActiveBoss != boss)
                    yield break;

                if (!owner.PhaseTransitionSFX.IsNull)
                    AudioManager.PlaySFX(owner.PhaseTransitionSFX, boss.transform.position);

                if (showHealthBar)
                    BossHealthBarUI.Instance?.PlayRefill(health.MaxHealth, health.MaxHealth, owner.RefillDuration);

                owner.Bus?.Publish(new BossPhaseChanged(owner, boss.Phase + 1, playMusic, dialoguePlayed));

                yield return new WaitForSeconds(owner.RefillDuration + owner.ResumeDelay);

                if (ActiveBoss != boss)
                    yield break;

                boss.SetPhase(boss.Phase + 1);
                health.RefillHealth();
                boss.ResumeAfterPhaseTransition();
            }
            finally
            {
                owner.BlockPlayerDamage(false);
                if (player != null && player.Controller != null)
                    player.Controller.FreezeMovement(false);
            }
        }

        public IEnumerator PlayDeathDialogueThenFinalize(Enemy bossEnemy, Player player)
        {
            DeathSequenceRunning = true;
            owner.BlockPlayerDamage(true);

            try
            {
                bossEnemy.FreezeForDeathSequence();
                player.Controller.FreezeMovement(true);

                if (owner.DeathDialogue != null && Services.TryGet(out IDialogueService dialogue) && dialogue.IsAvailable)
                {
                    dialogue.StartDialogue(owner.DeathDialogue, player);

                    if (dialogue.IsDialogueActive)
                        yield return new WaitUntil(() => !dialogue.IsDialogueActive);
                }

                bool hasCutscene = !string.IsNullOrEmpty(owner.DeathCutscene);

                if (hasCutscene)
                    yield return PlayCutscene(owner.DeathCutscene, player, bossEnemy);

                DeathSequenceRunning = false;
                if (bossEnemy != null)
                    bossEnemy.Context.Health.FinalizeDeath();

                if (owner.EndCreditsPending)
                {
                    StartEndCredits(hasCutscene ? 0f : owner.EndCreditsDelay);
                    yield break;
                }

                player.Controller.FreezeMovement(false);
            }
            finally
            {
                owner.BlockPlayerDamage(false);
            }
        }

        public IEnumerator PlayCutscene(string filename, Player player, Enemy bossEnemy = null)
        {
            if (string.IsNullOrEmpty(filename))
                yield break;

            if (CutscenePlayer.Instance == null)
            {
                Debug.LogWarning("[BossTrigger] Cutscene requested but not CutscenePlayer is loaded");
                yield break;
            }

            player.Controller.FreezeMovement(true);
            CutscenePlayer.Instance.SetCutsceneUIHidden(true);
            AudioManager.ToggleSFXMute();

            Coroutine fadeOut = Services.Get<IFadeService>().IsAvailable
                ? Services.Get<IFadeService>().FadeOut(owner.CutsceneFadeOutDuration)
                : null;

            IMusicService cutsceneMusic = Services.Get<IMusicService>();
            if (cutsceneMusic.IsAvailable)
            {
                cutsceneMusic.StopMusicForCutscene();
                yield return new WaitForSecondsRealtime(cutsceneMusic.StopFadeDuration);
            }

            if (fadeOut != null) yield return fadeOut;

            DeathSequenceRunning = false;
            if (bossEnemy != null)
                bossEnemy.Context.Health.FinalizeDeath();

            yield return CutscenePlayer.Instance.Play(filename);

            Services.Get<IMusicService>().RestartMusic();
            AudioManager.ToggleSFXMute();
            CutscenePlayer.Instance.SetCutsceneUIHidden(false);

            if (owner.EndCreditsPending) yield break;

            if (Services.Get<IFadeService>().IsAvailable)
                yield return Services.Get<IFadeService>().FadeIn(owner.CutsceneFadeInDuration);

            player.Controller.FreezeMovement(false);

            if (owner.ThoughtAfterCutscene)
            {
                Transform followTarget = null;

                if (Services.Get<IPlayerService>().Current != null)
                    followTarget = Services.Get<IPlayerService>().Current.transform;

                if (followTarget != null && owner.ThoughtLines != null)
                    owner.Run(PlaySpeechLinesRoutine(owner.ThoughtLines, followTarget));
            }
        }

        private IEnumerator PlaySpeechLinesRoutine(BossTrigger.SpeechLine[] lines, Transform target)
        {
            foreach (var line in lines)
            {
                if (string.IsNullOrEmpty(line.text)) continue;

                TutorialSpeechBubblePool.Instance.Show(line.text, target, owner.ThoughtDuration, line.effect);
                yield return new WaitForSecondsRealtime(owner.ThoughtDuration);
            }
        }

        private void StartEndCredits(float delay)
        {
            if (owner.EndCreditsStarted) return;
            owner.MarkEndCreditsStarted();
            owner.Run(EndCreditsRoutine(delay));
        }

        private IEnumerator EndCreditsRoutine(float delay)
        {
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            if (Services.TryGet(out IGameFlowService flow)) flow.PlayEndCredits();
        }

        public void LockCamera()
        {
            if (cameraLocked || !owner.LockCameraToArena || owner.ArenaBounds == null) return;

            lockedCamera = Services.Get<ICameraService>().Current;
            if (lockedCamera == null) return;

            lockedCamera.LockToBounds(owner.ArenaBounds.WorldBounds);
            cameraLocked = true;
        }

        public void ReleaseCamera()
        {
            if (!cameraLocked) return;
            cameraLocked = false;

            if (lockedCamera != null) lockedCamera.ReturnToNormalFollow();
            lockedCamera = null;
        }

        public void SetDoorsLocked(bool locked)
        {
            if (locked == doorsLockedByThis) return;
            doorsLockedByThis = locked;

            if (owner.ArenaColliders != null) owner.ArenaColliders.SetActive(locked);

            bool wasEngaged = BossTrigger.AnyBossEngaged;
            BossTrigger.AdjustEngagedCount(locked ? 1 : -1);

            if (BossTrigger.AnyBossEngaged != wasEngaged && owner.Bus != null)
                owner.Bus.Publish(new BossEngagementChanged(BossTrigger.AnyBossEngaged));
        }

        public bool DoorsLockedByThis => doorsLockedByThis;

        private void SetEngagedBackground(bool engaged)
        {
            if (engaged != backgroundFadedIn)
            {
                backgroundFadedIn = engaged;
                StartBackgroundFade(engaged ? 1f : 0f);
            }

            ParallaxBackground background = GameManager.Instance != null ? GameManager.Instance.Background : null;
            if (background == null) return;

            if (engaged && owner.EngagedLayerColors != null && owner.EngagedLayerColors.Count > 0)
            {
                background.SetOverrideColors(owner.EngagedLayerColors, owner.BackgroundBlendTime);
                backgroundOverridden = true;
            }
            else if (!engaged && backgroundOverridden)
            {
                background.ClearOverrideColors(owner.BackgroundBlendTime);
                backgroundOverridden = false;
            }
        }

        private void UpdateFadeTime()
        {
            if (owner.FadeWithBackground == null || owner.FadeWithBackground.Length == 0 || backgroundFade <= 0f) return;

            fadeBlock ??= new MaterialPropertyBlock();
            float elapsed = Time.unscaledTime - starsStartTime;

            foreach (SpriteRenderer sprite in owner.FadeWithBackground)
            {
                if (sprite == null) continue;
                sprite.GetPropertyBlock(fadeBlock);
                fadeBlock.SetFloat(UseCustomTimeId, 1f);
                fadeBlock.SetFloat(CustomTimeId, elapsed);
                sprite.SetPropertyBlock(fadeBlock);
            }
        }

        private void StartBackgroundFade(float target)
        {
            if (owner.FadeWithBackground == null || owner.FadeWithBackground.Length == 0) return;

            if (target > 0f) starsStartTime = Time.unscaledTime + owner.BackgroundBlendTime;

            if (backgroundFadeRoutine != null) owner.Stop(backgroundFadeRoutine);

            if (owner.BackgroundBlendTime <= 0f || !owner.isActiveAndEnabled)
            {
                SetFadeAlpha(target);
                return;
            }

            backgroundFadeRoutine = owner.Run(FadeBackgroundObjects(target));
        }

        private IEnumerator FadeBackgroundObjects(float target)
        {
            while (!Mathf.Approximately(backgroundFade, target))
            {
                SetFadeAlpha(Mathf.MoveTowards(backgroundFade, target, Time.unscaledDeltaTime / owner.BackgroundBlendTime));
                yield return null;
            }

            backgroundFadeRoutine = null;
        }

        public void SetFadeAlpha(float alpha)
        {
            backgroundFade = alpha;
            if (owner.FadeWithBackground == null) return;

            foreach (SpriteRenderer sprite in owner.FadeWithBackground)
            {
                if (sprite == null) continue;

                Color color = sprite.color;
                color.a = alpha;
                sprite.color = color;
                sprite.enabled = alpha > 0f;
            }
        }

        public void Cleanup()
        {
            SetEngagedBackground(false);

            if (engagedStats != null) engagedStats.OnDied -= HandlePlayerDied;
            engagedStats = null;

            if (ActiveBoss != null)
            {
                if (!DeathSequenceRunning)
                    ActiveBoss.Context.Health.DeferDeath = false;

                if (ActiveBoss.Context.Health.CurrentHealth > 0)
                    ActiveBoss.Context.Health.SetEngaged(false);

                if (onBossDamaged != null)
                    ActiveBoss.Context.Health.OnDamaged -= onBossDamaged;

                if (onBossDeath != null)
                    ActiveBoss.Context.Health.OnDeath -= onBossDeath;

                if (onHealthDepleted != null)
                    ActiveBoss.Context.Health.OnHealthDepleted -= onHealthDepleted;
            }

            ActiveBoss = null;
            EngagedPlayer = null;
            onBossDamaged = null;
            onBossDeath = null;
            onHealthDepleted = null;
        }

        public bool TryGetPhaseMusicLabel(int phase, out string parameter, out string label)
        {
            parameter = owner.MusicPhaseParameter;
            label = null;

            if (string.IsNullOrEmpty(owner.MusicPhaseParameter) || owner.PhaseMusicLabels == null) return false;

            int index = phase - 1;
            if (index < 0 || index >= owner.PhaseMusicLabels.Length) return false;

            label = owner.PhaseMusicLabels[index];
            return true;
        }
    }
}