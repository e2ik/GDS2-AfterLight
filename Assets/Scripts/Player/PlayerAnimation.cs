using UnityEngine;
using System.Collections;

[RequireComponent(typeof(Animator))]
public class PlayerAnimation : MonoBehaviour
{
    private Player player;
    private Rigidbody2D rb;
    private Animator animator;
    private PlayerVisualFx fx;

    public event System.Action SkillAnimationEnded;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int YVelocityHash = Animator.StringToHash("yVelocity");
    private static readonly int IsGroundedHash = Animator.StringToHash("isGrounded");
    private static readonly int IsWallSlidingHash = Animator.StringToHash("isWallSliding");
    private static readonly int IsDashingHash = Animator.StringToHash("isDashing");
    private static readonly int IsBouncingHash = Animator.StringToHash("isBouncing");
    private static readonly int IsDirectionalDashHash = Animator.StringToHash("isDirectionalDash");
    private static readonly int IsChargingSkillHash = Animator.StringToHash("isChargingSkill");
    private static readonly int IsParryingHash = Animator.StringToHash("isParrying");
    private static readonly int IsParrySuccessHash = Animator.StringToHash("isParrySuccess");
    private static readonly int IsAttackingHash = Animator.StringToHash("isAttacking");
    private static readonly int IsSkillingHash = Animator.StringToHash("isSkilling");
    private static readonly int IsPlungingHash = Animator.StringToHash("isPlunging");
    private static readonly int IsHurtHash = Animator.StringToHash("Hurt");
    private static readonly int IsHurtHeldHash = Animator.StringToHash("isHurtHeld");
    private static readonly int AttackIndexHash = Animator.StringToHash("AttackIndex");
    private static readonly int IsAboutToLandHash = Animator.StringToHash("isAboutToLand");
    private static readonly int ChargeProgressHash = Animator.StringToHash("ChargeProgress");
    private static readonly int IsDeadHash = Animator.StringToHash("isDead");
    private static readonly int IsClimbingHash = Animator.StringToHash("isClimbing");
    private static readonly int IsHealingHash = Animator.StringToHash("isHealing");

    [Header("Hurt Variants")]
    [SerializeField] private AnimationClip defaultHurtClip;
    [SerializeField] private bool holdHurtInAir = true;
    [SerializeField, Min(0f)] private float minHurtHoldTime = 0f;
    private float hurtHoldUntil;
    private bool hasHurtHeldParam;
    private AnimatorOverrideController hurtOverride;
    private AnimationClip activeHurtClip;

    [Header("Plunge Hit Hold")]
    [SerializeField, Min(0f)] private float plungeHitHoldTime = 0.5f;
    [SerializeField, Min(0f)] private float bounceAfterHoldTime = 0.25f;
    [SerializeField] private string plungeStateName = "Plunge";
    [SerializeField] private bool debugPlungeHold = false;
    private int lastPlungeHitCount;
    private float plungeHoldUntil;
    private float bounceAnimUntil;

    [Header("Parry Animation Sync")]
    [SerializeField] private string airParryState = "AirParry";
    [SerializeField] private string groundParryState = "GroundParry";

    private int airParryHash;
    private int groundParryHash;
    private bool wasGroundedForAnim;

    private string lastPlayedSkill = string.Empty;

    [Header("Attack States")]
    [SerializeField] private bool forceAttackStateOnStart = true;
    [SerializeField] private string[] groundAttackStates = { "p_attack", "p_combo1", "p_combo2" };
    [SerializeField] private string[] airAttackStates = { "p_airattack" };
    private int lastAttackSerial;

    [SerializeField] private bool syncHeldAnimToTicks = true;
    [SerializeField, Min(0.01f)] private float heldSkillMaxAnimSpeed = 1.3f;
    private bool heldSkillSpeedApplied;

    private void Awake()
    {
        player = GetComponentInParent<Player>();
        animator = GetComponent<Animator>();
        fx = GetComponent<PlayerVisualFx>();
        SetupHurtOverride();
        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.nameHash == IsHurtHeldHash && parameter.type == AnimatorControllerParameterType.Bool)
                hasHurtHeldParam = true;
        }
        if (rb == null) rb = GetComponentInParent<Rigidbody2D>();

        airParryHash = Animator.StringToHash(airParryState);
        groundParryHash = Animator.StringToHash(groundParryState);
    }

    private void LateUpdate()
    {
        if (player == null || rb == null) return;

        UpdateAnimationParameters();

        if (player.Stats.IsDead)
        {
            if (fx != null) fx.StopAllEffects();
            if (heldSkillSpeedApplied)
            {
                animator.speed = 1f;
                heldSkillSpeedApplied = false;
            }
            return;
        }

        HandleSkillAnimation();
        if (fx != null) fx.UpdateVisuals();
        HandleHeldSkillSpeed();
    }

    private void HandleHeldSkillSpeed()
    {
        PlayerCombatController combat = player.CombatController;
        bool held = combat != null && combat.IsHeldSkillActive;
        bool fastAttack = combat != null && !held && combat.IsAttacking && !combat.IsPlunging && !combat.IsSkilling
            && !Mathf.Approximately(combat.AttackSpeedMultiplier, 1f);

        if (held)
        {
            animator.speed = syncHeldAnimToTicks
                ? 1f / Mathf.Max(0.01f, combat.HeldSkillTickMultiplier)
                : Mathf.Lerp(1f, heldSkillMaxAnimSpeed, combat.HeldSkillRamp);
            heldSkillSpeedApplied = true;
        }
        else if (fastAttack)
        {
            animator.speed = combat.AttackSpeedMultiplier;
            heldSkillSpeedApplied = true;
        }
        else if (heldSkillSpeedApplied)
        {
            animator.speed = 1f;
            heldSkillSpeedApplied = false;
        }
    }

    private void ApplyPlungeHitHold(ref bool isPlunging, ref bool isBouncing)
    {
        int hitCount = player.CombatController.PlungeHitCount;
        bool plungeHit = hitCount != lastPlungeHitCount;
        lastPlungeHitCount = hitCount;

        if (plungeHit && plungeHitHoldTime > 0f)
        {
            plungeHoldUntil = Time.time + plungeHitHoldTime;
            bounceAnimUntil = plungeHoldUntil + bounceAfterHoldTime;
            if (debugPlungeHold) Debug.Log($"[PlungeHold] hit, holding until {plungeHoldUntil:F2}", this);
        }

        if (Time.time >= bounceAnimUntil) return;

        string reason = player.Controller.GetPlungeHoldCancelReason(Time.time < hurtHoldUntil);
        if (reason != null && !plungeHit)
        {
            if (debugPlungeHold) Debug.Log($"[PlungeHold] cancelled: {reason}", this);
            plungeHoldUntil = 0f;
            bounceAnimUntil = 0f;
            return;
        }

        if (Time.time < plungeHoldUntil)
        {
            isPlunging = true;
            isBouncing = false;
            ForcePlungeState();
        }
        else
        {
            isBouncing = true;
        }
    }

    private void ForceAttackStateOnStart(int attackIndex, bool grounded)
    {
        int serial = player.CombatController.AttackSerial;
        if (serial == lastAttackSerial) return;
        lastAttackSerial = serial;

        if (!forceAttackStateOnStart || player.CombatController.IsDashAttack) return;

        string[] states = grounded ? groundAttackStates : airAttackStates;
        if (states == null || states.Length == 0) return;

        string stateName = states[Mathf.Clamp(attackIndex - 1, 0, states.Length - 1)];
        if (string.IsNullOrEmpty(stateName)) return;

        int hash = Animator.StringToHash(stateName);
        if (!animator.HasState(0, hash)) return;

        animator.Play(hash, 0, 0f);
    }

    private void ForcePlungeState()
    {
        if (string.IsNullOrEmpty(plungeStateName)) return;

        int hash = Animator.StringToHash(plungeStateName);
        if (!animator.HasState(0, hash)) return;

        AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
        bool inPlunge = current.shortNameHash == hash;
        bool leaving = animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).shortNameHash != hash;

        if (inPlunge && !leaving) return;

        float time = inPlunge ? current.normalizedTime : 1f;
        animator.Play(hash, 0, time);
    }

    private void UpdateAnimationParameters()
    {
        bool isDead = player.Stats.IsDead;
        animator.SetBool(IsDeadHash, isDead);

        if (isDead)
        {
            animator.SetFloat(SpeedHash, 0f);
            animator.SetFloat(YVelocityHash, 0f);
            animator.SetBool(IsGroundedHash, true);
            animator.SetBool(IsAboutToLandHash, false);

            animator.SetBool(IsWallSlidingHash, false);
            animator.SetBool(IsDashingHash, false);
            animator.SetBool(IsDirectionalDashHash, false);
            animator.SetBool(IsBouncingHash, false);

            animator.SetBool(IsChargingSkillHash, false);
            animator.SetFloat(ChargeProgressHash, 0f);

            animator.SetBool(IsParryingHash, false);
            animator.SetBool(IsParrySuccessHash, false);

            animator.SetBool(IsAttackingHash, false);
            animator.SetInteger(AttackIndexHash, 0);
            animator.SetBool(IsSkillingHash, false);
            animator.SetBool(IsPlungingHash, false);

            animator.SetBool(IsClimbingHash, false);
            animator.SetBool(IsHealingHash, false);

            return;
        }

        bool isParrying = player.CombatController.IsParrying;
        bool aboutToLand = player.Controller.IsAboutToLand(out RaycastHit2D hit);
        animator.SetBool(IsAboutToLandHash, aboutToLand);

        animator.SetBool(IsChargingSkillHash, player.CombatController.IsChargeInputHeld);
        float maxDur = player.CombatController.ChargingSkillMaxDur;
        float chargeProgress = Mathf.Clamp01(player.CombatController.ChargingSkillTimer / maxDur);
        animator.SetFloat(ChargeProgressHash, chargeProgress);

        animator.SetBool(IsParryingHash, isParrying);
        animator.SetBool(IsParrySuccessHash, player.CombatController.IsParrySuccess);

        bool isSkilling = player.CombatController.IsSkilling;
        bool isPlunging = player.CombatController.IsPlunging;
        bool isBouncing = player.Controller.IsBouncing;
        ApplyPlungeHitHold(ref isPlunging, ref isBouncing);

        bool attackSuppressed = player.Controller.IsAttackSuppressed(isPlunging);
        bool isAttacking = attackSuppressed ? false : player.CombatController.IsAttacking;
        int attackIndex = attackSuppressed ? 0 : player.CombatController.CurrentComboIndex;

        animator.SetBool(IsAttackingHash, isAttacking);
        animator.SetInteger(AttackIndexHash, attackIndex);

        animator.SetBool(IsSkillingHash, isSkilling);
        animator.SetBool(IsPlungingHash, isPlunging);
        animator.SetBool(IsDashingHash, player.Controller.IsDashing);
        animator.SetBool(IsClimbingHash, player.Controller.IsClimbing);
        animator.SetBool(IsHealingHash, player.Controller.IsHealing);

        if (isSkilling) return;

        bool groundedForAnim = isAttacking
            ? player.CombatController.AttackStartedGrounded
            : player.Controller.IsGrounded;

        bool holdingHurt = Time.time < hurtHoldUntil;
        if (holdingHurt) groundedForAnim = true;
        if (hasHurtHeldParam) animator.SetBool(IsHurtHeldHash, holdingHurt);

        SyncParryAcrossGroundChange(isParrying, groundedForAnim);

        animator.SetFloat(SpeedHash, Mathf.Abs(rb.linearVelocityX));
        animator.SetFloat(YVelocityHash, holdingHurt ? 0f : rb.linearVelocityY);
        animator.SetBool(IsGroundedHash, groundedForAnim);

        if (isAttacking) ForceAttackStateOnStart(attackIndex, groundedForAnim);
        else lastAttackSerial = player.CombatController.AttackSerial;
        animator.SetBool(IsWallSlidingHash, player.Controller.IsWallSliding);
        animator.SetBool(IsBouncingHash, isBouncing);
        animator.SetBool(IsDirectionalDashHash, player.Controller.IsDirectionalDash);
        animator.SetBool(IsChargingSkillHash, player.CombatController.IsChargeInputHeld);
    }

    private void HandleSkillAnimation()
    {
        if (player.CombatController.IsSkilling)
        {
            string currentGem = player.CombatController.CurrentSkillGemName;

            if (!string.IsNullOrEmpty(currentGem) && lastPlayedSkill != currentGem)
            {
                animator.Play(currentGem);
                lastPlayedSkill = currentGem;
            }
        }
        else
        {
            lastPlayedSkill = string.Empty;
        }
    }

    public void EndSkillAnimation()
    {
        SkillAnimationEnded?.Invoke();
    }

    #region Hit & Knockback Animation

    private void SetupHurtOverride()
    {
        if (defaultHurtClip == null || animator == null || animator.runtimeAnimatorController == null) return;

        hurtOverride = animator.runtimeAnimatorController as AnimatorOverrideController;
        if (hurtOverride == null)
        {
            hurtOverride = new AnimatorOverrideController(animator.runtimeAnimatorController);
            animator.runtimeAnimatorController = hurtOverride;
        }
    }

    public void PlayHurtAnimation(AnimationClip hurtClip = null, Color? flashColor = null)
    {
        if (hurtOverride != null && hurtClip != activeHurtClip)
        {
            hurtOverride[defaultHurtClip] = hurtClip;
            activeHurtClip = hurtClip;
        }

        AnimationClip shownClip = hurtClip != null ? hurtClip : defaultHurtClip;
        if (holdHurtInAir && shownClip != null)
            hurtHoldUntil = Time.time + Mathf.Max(shownClip.length, minHurtHoldTime);

        animator.SetTrigger(IsHurtHash);
        if (fx != null) fx.FlashRedOnHit(flashColor);
        CamControls.Shake(0.1f, 0.8f);
    }

    #endregion

    #region FX forwarders

    public void PlayHealingEffect() { if (fx != null) fx.PlayHealingEffect(); }
    public void FlashRedOnHit(Color? flashColor = null) { if (fx != null) fx.FlashRedOnHit(flashColor); }
    public void FlashOnHeal() { if (fx != null) fx.FlashOnHeal(); }
    public void FlashGreenOnParrySuccess() { if (fx != null) fx.FlashGreenOnParrySuccess(); }
    public void TriggerSpinSkillEffect() { if (fx != null) fx.TriggerSpinSkillEffect(); }
    public void TriggerJumpEffect(bool isWallJump, float wallDir = 0f) { if (fx != null) fx.TriggerJumpEffect(isWallJump, wallDir); }
    public void TriggerJumpEffectAt(Vector2 position, Vector2 normal) { if (fx != null) fx.TriggerJumpEffectAt(position, normal); }
    public void TriggerDashEffect() { if (fx != null) fx.TriggerDashEffect(); }
    public void TriggerTurnDustEffect(int newFacingDirection) { if (fx != null) fx.TriggerTurnDustEffect(newFacingDirection); }
    public void TriggerLandingEffect() { if (fx != null) fx.TriggerLandingEffect(); }
    public void TriggerPlungeLandEffect() { if (fx != null) fx.TriggerPlungeLandEffect(); }
    public void StopWallSlideEffect() { if (fx != null) fx.StopWallSlideEffect(); }

    #endregion

    #region Parry sync

    private void SyncParryAcrossGroundChange(bool isParrying, bool groundedNow)
    {
        if (isParrying && groundedNow != wasGroundedForAnim)
        {
            AnimatorStateInfo info = animator.IsInTransition(0)
                ? animator.GetNextAnimatorStateInfo(0)
                : animator.GetCurrentAnimatorStateInfo(0);

            int from = wasGroundedForAnim ? groundParryHash : airParryHash;
            int to = groundedNow ? groundParryHash : airParryHash;

            if (info.shortNameHash == from || info.fullPathHash == from)
                animator.Play(to, 0, info.normalizedTime);
        }

        wasGroundedForAnim = groundedNow;
    }

    #endregion
}