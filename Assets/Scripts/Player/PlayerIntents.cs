using UnityEngine;

// Transient per-frame input intents. Input callbacks write here; movement code reads. One place in, one place out.
public class PlayerIntents
{
    public Vector2 Move;
    public bool JumpPressed;
    public bool JumpReleased;
    public bool JumpHeld;
    public bool DashPressed;
    public bool DashReleased;
    public bool Heal;
    public bool Inventory;
    public bool Up;
    public bool Down;

    public void ConsumeJump()
    {
        JumpPressed = false;
        JumpReleased = false;
    }

    public void ConsumeJumpPressed() => JumpPressed = false;

    public void ReleaseJumpCut() => JumpReleased = false;

    public void ConsumeDash()
    {
        DashPressed = false;
        DashReleased = false;
    }
}