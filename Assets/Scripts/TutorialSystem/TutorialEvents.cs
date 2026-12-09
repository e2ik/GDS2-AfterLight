using System;

namespace Tutorial
{
    public static class TutorialEvents
    {
        public const string SwitchUsed = "SwitchUsed";
        public const string ChestOpened = "ChestOpened";
        public const string ItemPickedUp = "ItemPickedUp";
        public const string WeaponPickedUp = "WeaponPickedUp";
        public const string GearPickedUp = "GearPickedUp";
        public const string GemPickedUp = "GemPickedUp";
        public const string PrimaryGemPickedUp = "PrimaryGemPickedUp";
        public const string SecondaryGemPickedUp = "SecondaryGemPickedUp";
        public const string KeyPickedUp = "KeyPickedUp";
        public const string LorePickedUp = "LorePickedUp";
        public const string PickedUpPrefix = "PickedUp:";

        public const string PlayerJumped = "PlayerJumped";
        public const string PlayerDashed = "PlayerDashed";
        public const string PlayerBackDashed = "PlayerBackDashed";
        public const string PlayerWallSlid = "PlayerWallSlid";
        public const string PlayerWallJumped = "PlayerWallJumped";
        public const string PlayerClimbed = "PlayerClimbed";
        public const string PlayerHealed = "PlayerHealed";
        public const string PlayerHit = "PlayerHit";
        public const string PlayerDroppedThrough = "PlayerDroppedThrough";
        public const string PlayerOnDropPlatform = "PlayerOnDropPlatform";

        public const string InventoryOpened = "InventoryOpened";
        public const string WindowOpenedPrefix = "WindowOpened:";

        public const string FastTravelUsed = "FastTravelUsed";
        public const string MapOpened = "MapOpened";
        public const string MapClosed = "MapClosed";

        public const string EnemyHit = "EnemyHit";
        public const string EnemyComboFinished = "EnemyComboFinished";
        public const string EnemyCrit = "EnemyCrit";
        public const string EnemySkillHit = "EnemySkillHit";
        public const string EnemyReflectHit = "EnemyReflectHit";
        public const string EnemyKilled = "EnemyKilled";
        public const string EnemyAggroed = "EnemyAggroed";
        public const string EnemyHeavyAttack = "EnemyHeavyAttack";

        public static void Raise(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            Services.Get<EventBus>().Publish(new TutorialRaised(key));
        }
    }

    public readonly struct TutorialRaised
    {
        public readonly string Key;

        public TutorialRaised(string key)
        {
            Key = key;
        }
    }
}