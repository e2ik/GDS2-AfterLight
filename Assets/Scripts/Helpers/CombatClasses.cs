using UnityEngine;

public struct AttackContext
{
    public GameObject PlayerGO { get; set; }
    public PlayerController PlayerController { get; set; }
    public PlayerCombatController Combat { get; set; }
    public MonoBehaviour Runner;

    public Vector2 OriginPoint;
    public float BaseAttackDamage;
    public float BaseAttackCrit;
    public float BaseAttackRange;

    public EDamageType DamageType;

    public bool AppliesDot;
    public float DotDamagePercent;
    public float DotTickInterval;
    public float DotDuration;
    public int DotMaxStacks;

    public bool ChargesSkillMeter;
    public float ChargeAmount;

    public float SkillModifierBonus;

    public bool HasRoll;
    public float RollQuality;
    public ERollTier RollTier;

    public bool IsComboFinisher;
    public int ComboIndex;
}

public enum ERollTier
{
    None,
    Whiff,
    Normal,
    Nice,
    Jackpot
}

public enum EDamageType
{
    Base,
    Skill,
    Dot,
    Reflect
}