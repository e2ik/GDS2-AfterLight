using System;
using UnityEngine;

public enum PlayerState
{
    Dead,
    Staggered,
    Bouncing,
    Healing,
    Climbing,
    WallSliding,
    Dashing,
    Parrying,
    Plunging,
    Skilling,
    ChargingSkill,
    Attacking,
    Airborne,
    Grounded,
}

[DefaultExecutionOrder(100)]
public class PlayerStateMachine : MonoBehaviour
{
    private PlayerController _controller;
    private PlayerController Controller => _controller ??= GetComponent<PlayerController>();

    private PlayerCombatController _combat;
    private PlayerCombatController Combat => _combat ??= GetComponent<PlayerCombatController>();

    private PlayerStats _stats;
    private PlayerStats Stats => _stats ??= GetComponent<PlayerStats>();

    private Rigidbody2D _rigidbody;
    private Rigidbody2D Rigidbody => _rigidbody ??= GetComponent<Rigidbody2D>();

    public event Action<PlayerState, PlayerState> OnStateChanged;

    private PlayerState _lastReportedState;

    public PlayerState CurrentState => ComputeState();

    private void Awake()
    {
        _lastReportedState = ComputeState();
    }

    private void Update()
    {
        PlayerState current = ComputeState();
        if (current == _lastReportedState) return;

        PlayerState previous = _lastReportedState;
        _lastReportedState = current;
        OnStateChanged?.Invoke(previous, current);
    }

    private PlayerState ComputeState()
    {
        PlayerController controller = Controller;
        PlayerContext ctx = controller != null ? controller.Context : null;
        PlayerCombatController combat = ctx != null ? ctx.Combat : Combat;
        PlayerStats stats = ctx != null ? ctx.Health : Stats;

        if (ctx != null)
        {
            if (ctx.IsDead) return PlayerState.Dead;
            if (ctx.IsStaggered) return PlayerState.Staggered;
            if (ctx.IsBouncing) return PlayerState.Bouncing;
            if (ctx.IsHealing) return PlayerState.Healing;
            if (ctx.IsClimbing) return PlayerState.Climbing;
            if (ctx.IsWallSliding) return PlayerState.WallSliding;
            if (ctx.IsDashing) return PlayerState.Dashing;
        }
        else
        {
            if (stats != null && stats.IsDead) return PlayerState.Dead;
            if (controller != null)
            {
                if (controller.IsStaggered) return PlayerState.Staggered;
                if (controller.IsBouncing) return PlayerState.Bouncing;
                if (controller.IsHealing) return PlayerState.Healing;
                if (controller.IsClimbing) return PlayerState.Climbing;
                if (controller.IsWallSliding) return PlayerState.WallSliding;
                if (controller.IsDashing) return PlayerState.Dashing;
            }
        }

        if (combat != null)
        {
            if (combat.IsParrying) return PlayerState.Parrying;
            if (combat.IsPlunging) return PlayerState.Plunging;
            if (combat.IsSkilling) return PlayerState.Skilling;
            if (combat.IsChargeInputHeld) return PlayerState.ChargingSkill;
            if (combat.IsAttacking) return PlayerState.Attacking;
        }

        if (ctx != null ? ctx.IsGrounded : (controller != null && controller.IsGrounded))
            return PlayerState.Grounded;
        return PlayerState.Airborne;
    }

    public bool IsPerformingAction
    {
        get
        {
            PlayerCombatController combat = Combat;
            if (combat != null && (combat.IsAttacking || combat.IsSkilling || combat.IsChargeInputHeld)) return true;

            PlayerController controller = Controller;
            return controller != null && controller.IsDashing;
        }
    }

    public bool IsAttackSuppressed(bool plungeHoldForced)
    {
        PlayerCombatController combat = Combat;
        if (combat == null) return plungeHoldForced;
        return combat.IsParrying || combat.IsSkilling || combat.IsPlunging || plungeHoldForced;
    }

    public string GetPlungeHoldCancelReason(bool hurtHoldActive)
    {
        PlayerController controller = Controller;
        PlayerCombatController combat = Combat;

        if (controller != null)
        {
            if (controller.IsGrounded)
            {
                Rigidbody2D rb = Rigidbody;
                if (rb != null && rb.linearVelocityY <= 0.01f) return "grounded";
            }
            if (controller.IsDashing) return "dashing";
            if (controller.IsWallSliding) return "wall sliding";
            if (controller.IsClimbing) return "climbing";
        }

        if (hurtHoldActive) return "hurt";

        if (combat != null)
        {
            if (combat.IsPlunging) return "plunging again";
            if (combat.IsAttacking) return "attacking";
            if (combat.IsSkilling) return "skilling";
            if (combat.IsParrying) return "parrying";
        }

        return null;
    }
}
