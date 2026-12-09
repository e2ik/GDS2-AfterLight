using UnityEngine;

public interface IGameConfigService
{
    bool TutorialsDisabled { get; }
    bool OneHitKillEnemies { get; }
    bool SkillMeterAlwaysFull { get; }
    bool GodMode { get; }
    bool PreventPlayerDeath { get; }
    bool ProjectilesIgnoreParryDirection { get; }

    int MaxConcurrentAttackers { get; }
    float AttackSlotCooldown { get; }
    float ExtraAttackerChance { get; }
    int MaxExtraAttackers { get; }
    float ExtraAttackerRollInterval { get; }

    RarityWeights DefaultRarityOdds { get; }

    Color GetRarityColor(ERarity rarity);
    Color GetAttackForceColor(AttackForce force);

    Color KeyItemColor { get; }
    Color LoreItemColor { get; }
}