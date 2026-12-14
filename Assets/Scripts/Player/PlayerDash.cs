using FMODUnity;
using Tutorial;
using UnityEngine;

// Dash state machine, extracted from PlayerController. Tuning stays on the controller.
public class PlayerDash
{
    private readonly PlayerController owner;
    public PlayerIntents Intents;

    // Tuning, mirrored from the controller's serialized fields.
    public float DashVelocity;
    public float BackDashMultiplier;
    public float DashDuration;
    public float DashCoolDown;
    public float DashSkillEnergyCost;
    public float NeutralDashInvulnExtension;
    public bool DirectionalDashInvulnerable;
    public bool PreventDashBumpFlag;
    public float DashFlatGroundNormalY;
    public float PerfectDodgeWindow;
    public EventReference DashEvent;

    // State
    public bool IsDashing { get; private set; }
    public bool IsDashLocked { get; private set; }
    public bool IsDirectionalDash { get; private set; }
    public float NeutralDashInvulnTimer { get; private set; }

    private float dashTimer;
    private float dashDirection;
    private float neutralDashStartTime = float.NegativeInfinity;
    private AirOnlyCollisionPlatform[] airPlatformCache;

    public PlayerDash(PlayerController owner)
    {
        this.owner = owner;
    }

    // Called by the controller's Update to tick the post-dash invulnerability window.
    public void TickInvulnerability(float deltaTime)
    {
        if (NeutralDashInvulnTimer > 0f) NeutralDashInvulnTimer -= deltaTime;
    }

    public bool IsNeutralDash => IsDashing && !IsDirectionalDash;
    public bool IsInPerfectDodgeWindow => IsNeutralDash && !IsDashLocked && Time.time - neutralDashStartTime <= PerfectDodgeWindow;
    public bool IsNeutralDashInvulnerable => IsNeutralDash || NeutralDashInvulnTimer > 0f;
    public bool IsDirectionalDashInvulnerable => DirectionalDashInvulnerable && IsDashing && IsDirectionalDash && !IsDashLocked;
    public bool IsInvulnerable => IsNeutralDashInvulnerable || IsDirectionalDashInvulnerable;

    // Per-physics-step entry point (was PlayerController.HandleDash).
    public void Handle()
    {
        dashTimer = IsDashing ? DashCoolDown : dashTimer - Time.fixedDeltaTime;

        if (Intents.DashPressed && owner.IsGrounded && dashTimer <= 0f)
        {
            PlayerCombatController combat = owner.Combat;
            if (owner.IsClimbing) return;
            if (owner.IsHealing) return;
            if (combat.IsPlunging) return;
            if (owner.IsBouncing) return;
            if (combat.IsChargeInputHeld) return;
            if (combat.IsSkilling) return;
            if (combat.SkillMeter <= 0f) return;
            if (combat.IsParrying) combat.CancelParry();
            if (owner.IsMovementFrozen) return;
            if (combat.IsAttacking) combat.ForceCancelAttack();

            combat.ChargeSkillMeter(-DashSkillEnergyCost);
            AudioManager.PlaySFX(DashEvent);

            IsDashing = true;
            IsDashLocked = false;

            combat.NotifyDashInputReceived();

            float activeDuration = DashDuration;

            if (Mathf.Abs(owner.HorizontalInput) > PlayerController.InputDeadzone)
            {
                IsDirectionalDash = true;
                dashDirection = Mathf.Sign(owner.HorizontalInput);

                if (owner.FacingDirection != dashDirection)
                {
                    owner.FlipTo((int)dashDirection);
                }
            }
            else
            {
                IsDirectionalDash = false;
                neutralDashStartTime = Time.time;
                dashDirection = -owner.FacingDirection;
                activeDuration *= BackDashMultiplier;
            }

            IgnoreAirPlatforms(activeDuration);

            owner.Body.linearVelocity = new Vector2(dashDirection * DashVelocity, owner.Body.linearVelocity.y);

            owner.Animation.TriggerDashEffect();
            TutorialEvents.Raise(TutorialEvents.PlayerDashed);
            if (!IsDirectionalDash) TutorialEvents.Raise(TutorialEvents.PlayerBackDashed);

            Intents.ConsumeDash();

            owner.InvokeStopDash(activeDuration);
        }

        if (Intents.DashReleased) Intents.ConsumeDash();
    }

    // Was PlayerController.PreventDashBump.
    public void PreventBump()
    {
        if (!PreventDashBumpFlag || !IsDashing || !owner.IsGrounded) return;
        if (Time.fixedTime - owner.LastJumpTime < 0.1f) return;
        if (owner.CurrentSurfaceNormal.y < DashFlatGroundNormalY) return;
        if (owner.Body.linearVelocityY <= 0f) return;

        owner.Body.linearVelocityY = 0f;
    }

    // Was PlayerController.ForceNeutralDash.
    public bool ForceNeutral()
    {
        if (owner.IsMovementFrozen || owner.IsClimbing || owner.IsStaggered) return false;

        PlayerCombatController combat = owner.Combat;
        if (combat.IsParrying) combat.CancelParry();
        if (combat.IsAttacking) combat.ForceCancelAttack();

        IsDashing = true;
        IsDashLocked = false;
        IsDirectionalDash = false;
        neutralDashStartTime = Time.time;
        dashDirection = -owner.FacingDirection;

        float activeDuration = DashDuration * BackDashMultiplier;

        IgnoreAirPlatforms(activeDuration);

        owner.Body.linearVelocity = new Vector2(dashDirection * DashVelocity, owner.Body.linearVelocity.y);
        owner.Animation.TriggerDashEffect();

        Intents.ConsumeDash();

        owner.InvokeStopDash(activeDuration);
        return true;
    }

    // Was PlayerController.SetDashLockedDuringAttack.
    public void SetLocked(bool locked)
    {
        if (locked)
        {
            owner.CancelStopDash();
            IsDashing = true;
            IsDashLocked = true;
        }
        else
        {
            Stop();
        }
    }

    // Was PlayerController.CancelDash.
    public void Cancel()
    {
        owner.CancelStopDash();
        Stop();
    }

    internal void Stop()
    {
        if (IsDashing && !IsDirectionalDash && !IsDashLocked)
            NeutralDashInvulnTimer = NeutralDashInvulnExtension;

        IsDashing = false;
        IsDashLocked = false;
    }

    private void IgnoreAirPlatforms(float duration)
    {
        if (airPlatformCache == null || airPlatformCache.Length == 0)
        {
            airPlatformCache = Object.FindObjectsByType<AirOnlyCollisionPlatform>(FindObjectsSortMode.None);
        }
        else
        {
            foreach (var platform in airPlatformCache)
            {
                if (platform == null)
                {
                    airPlatformCache = Object.FindObjectsByType<AirOnlyCollisionPlatform>(FindObjectsSortMode.None);
                    break;
                }
            }
        }

        foreach (var platform in airPlatformCache)
        {
            platform.IgnoreCollisionFor(owner.PlayerColliders, duration);
        }
    }
}