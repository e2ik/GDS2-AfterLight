using System;
using FMODUnity;

// Heal charges owned by PlayerController; notifies the HUD on every change.
public class PlayerHealController
{
    public event Action<int> OnUpdateHeals;

    private readonly PlayerStats stats;
    private int current;
    private readonly int max;
    private float healAmount;
    private readonly EventReference healSound;

    public PlayerHealController(PlayerStats stats, int max, float healAmount, EventReference healSound)
    {
        this.stats = stats;
        this.max = max;
        this.healAmount = healAmount;
        this.healSound = healSound;
        current = max;
    }

    public int GetCurrentHealCount() => current;

    public void ResetHeals()
    {
        current = max;
        OnUpdateHeals?.Invoke(current);
    }

    public void SetAmountOfHeals(int amount)
    {
        current = amount;
        OnUpdateHeals?.Invoke(current);
    }

    public void TryUseHeal()
    {
        if (current <= 0) return;
        current--;
        OnUpdateHeals?.Invoke(current);
        AudioManager.PlaySFX(healSound);
        stats.Heal(healAmount);
    }

    public void SetHealAmount(float amount) => healAmount = amount;
}