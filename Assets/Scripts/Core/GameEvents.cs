public readonly struct PlayerSpawned
{
    public readonly Player Player;
    public PlayerSpawned(Player player) { Player = player; }
}

public readonly struct PlayerDespawned
{
    public readonly Player Player;
    public PlayerDespawned(Player player) { Player = player; }
}

public readonly struct CameraRegistered
{
    public readonly CameraFollow2D Camera;
    public CameraRegistered(CameraFollow2D camera) { Camera = camera; }
}

public readonly struct CameraUnregistered
{
    public readonly CameraFollow2D Camera;
    public CameraUnregistered(CameraFollow2D camera) { Camera = camera; }
}

public readonly struct EnemyDamaged
{
    public readonly Enemies.EnemyHealth Health;
    public readonly Enemies.DamageInfo Info;
    public EnemyDamaged(Enemies.EnemyHealth health, Enemies.DamageInfo info) { Health = health; Info = info; }
}

public readonly struct ItemCollected
{
    public readonly WorldItem Item;
    public readonly ERarity? Rarity;
    public ItemCollected(WorldItem item, ERarity? rarity) { Item = item; Rarity = rarity; }
}

public readonly struct DeviceChanged
{
    public readonly InputDeviceType Device;
    public DeviceChanged(InputDeviceType device) { Device = device; }
}

public readonly struct GemEnergyGained
{
    public readonly PlayerCombatController Source;
    public readonly float Amount;
    public GemEnergyGained(PlayerCombatController source, float amount) { Source = source; Amount = amount; }
}

public readonly struct AttackDodged
{
    public readonly Enemies.HitBox HitBox;
    public readonly bool IsPerfect;
    public AttackDodged(Enemies.HitBox hitBox, bool isPerfect) { HitBox = hitBox; IsPerfect = isPerfect; }
}

public readonly struct RespawnStarted { }

public readonly struct DefeatedReset { }

public readonly struct UIWindowShown
{
    public readonly UIWindowAnimator Window;
    public UIWindowShown(UIWindowAnimator window) { Window = window; }
}

public readonly struct BindingsReset { }
