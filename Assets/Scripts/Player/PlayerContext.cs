using UnityEngine;

// Bundle of the player's live references and locomotion facts, mirroring Enemies.EnemyContext.
public class PlayerContext
{
    public Transform Self { get; }
    public Rigidbody2D Body { get; }
    public PlayerStats Health { get; }
    public PlayerCombatController Combat { get; }
    public PlayerController Locomotion { get; }
    public PlayerAnimation Animation { get; }

    public PlayerContext(
        Transform self,
        Rigidbody2D body,
        PlayerStats health,
        PlayerCombatController combat,
        PlayerController locomotion,
        PlayerAnimation animation)
    {
        Self = self;
        Body = body;
        Health = health;
        Combat = combat;
        Locomotion = locomotion;
        Animation = animation;
    }

    // Live locomotion facts, passed through so clusters read one object.
    public bool IsGrounded => Locomotion != null && Locomotion.IsGrounded;
    public bool IsDashing => Locomotion != null && Locomotion.IsDashing;
    public bool IsClimbing => Locomotion != null && Locomotion.IsClimbing;
    public bool IsWallSliding => Locomotion != null && Locomotion.IsWallSliding;
    public bool IsStaggered => Locomotion != null && Locomotion.IsStaggered;
    public bool IsBouncing => Locomotion != null && Locomotion.IsBouncing;
    public bool IsHealing => Locomotion != null && Locomotion.IsHealing;
    public int FacingDirection => Locomotion != null ? Locomotion.FacingDirection : 1;
    public Bounds BodyBounds => Locomotion != null ? Locomotion.BodyBounds : default;
    public bool IsDead => Health != null && Health.IsDead;
}