using Enemies;
using UnityEngine;

// Secondary-gem passive logic (hyper-armour, energy gain, reflect) owned by PlayerCombatController.
public class PlayerSecondaryGemController
{
    private readonly PlayerCombatController owner;
    private readonly Player player;

    public PlayerSecondaryGemController(PlayerCombatController owner, Player player)
    {
        this.owner = owner;
        this.player = player;
    }

    private SecondaryGemInstance EquippedGem =>
        player != null && player.Equipment != null ? player.Equipment.SecondaryGem : null;

    public bool HasAttackGem => HasGemOfType(SGemType.Attack);

    public bool HasAttackHyperArmor =>
        (owner.AttackGemHyperArmor && (owner.IsAttacking || owner.IsSkilling || owner.IsChargingSkill) && HasAttackGem)
        || HasSkillComboHyperArmor;

    public bool HasSkillComboHyperArmor => (owner.IsSkilling || owner.IsChargingSkill) && MatchesSkillHyperArmorCombo();

    public float AttackSpeedMultiplier => HasAttackGem ? 1f + owner.AttackGemAttackSpeedBonus : 1f;

    public float EffectiveAttackCooldown => HasAttackGem ? owner.AttackCoolDown * (1f - owner.AttackGemCooldownReduction) : owner.AttackCoolDown;

    public bool CanParryHeavy
    {
        get
        {
            if (!owner.ReflectGemParriesHeavy || player == null || player.Equipment == null) return false;
            SecondaryGemInstance gem = EquippedGem;
            if (gem == null || string.IsNullOrEmpty(gem.InstTemplateID) || gem.Type != SGemType.Parry) return false;
            SecondaryGemBehaviourDefinition def = GameDatabase.GetSecondaryTemplateFromID(gem.InstTemplateID);
            return def != null && def.GetPassiveType(gem) == PassiveType.Reflect;
        }
    }

    private bool HasGemOfType(SGemType type)
    {
        SecondaryGemInstance gem = EquippedGem;
        return gem != null && !string.IsNullOrEmpty(gem.InstTemplateID) && gem.Type == type;
    }

    private bool MatchesSkillHyperArmorCombo()
    {
        if (owner.SkillHyperArmorCombos == null || owner.SkillHyperArmorCombos.Length == 0 || player == null || player.Equipment == null) return false;
        PrimaryGemBehaviourDefinition skill = player.Equipment.SpecialAttackDef;
        SecondaryGemInstance gem = EquippedGem;
        if (skill == null || gem == null || string.IsNullOrEmpty(gem.InstTemplateID)) return false;
        SecondaryGemBehaviourDefinition gemDef = GameDatabase.GetSecondaryTemplateFromID(gem.InstTemplateID);
        if (gemDef == null) return false;
        foreach (PlayerCombatController.SkillHyperArmorCombo combo in owner.SkillHyperArmorCombos)
            if (combo != null && combo.skillGem == skill && combo.secondaryGem == gemDef) return true;
        return false;
    }

    public float GetAttackModifierBonus()
    {
        SecondaryGemInstance gem = EquippedGem;
        return gem != null && !string.IsNullOrEmpty(gem.InstTemplateID) && gem.Type == SGemType.Attack ? owner.AttackGemModifierBonus : 0f;
    }

    public float GetSkillModifierBonus()
    {
        SecondaryGemInstance gem = EquippedGem;
        return gem != null && !string.IsNullOrEmpty(gem.InstTemplateID) && gem.Type == SGemType.Skill ? owner.SkillGemModifierBonus : 0f;
    }

    public void CheckEnergyChargePassive(bool isAttack, AttackContext context)
    {
        SecondaryGemInstance gem = EquippedGem;
        if (gem == null || string.IsNullOrEmpty(gem.InstTemplateID)) return;
        if ((gem.Type == SGemType.Attack && isAttack) || gem.Type == SGemType.Skill && !isAttack)
            owner.GainGemEnergy(context.ChargeAmount);
    }

    public void TryModifyParry(float incomingDamage, Collider2D col)
    {
        SecondaryGemInstance gem = EquippedGem;
        if (gem == null || string.IsNullOrEmpty(gem.InstTemplateID) || gem.Type != SGemType.Parry) return;
        SecondaryGemBehaviourDefinition def = GameDatabase.GetSecondaryTemplateFromID(gem.InstTemplateID);
        if (def == null) return;
        switch (def.GetPassiveType(gem))
        {
            case PassiveType.Energy:
                owner.GainGemEnergy(gem.InstRolledChargeAmount);
                break;
            case PassiveType.Reflect:
                TryReflectDmg(def, col, incomingDamage);
                break;
        }
    }

    private float GetDefenseReflectMultiplier()
    {
        float defense = player != null && player.Stats != null ? player.Stats.TotalDefense : 0f;
        return Mathf.Min(1f + Mathf.Max(0f, defense) * owner.ReflectBonusPerDefense, owner.MaxDefenseReflectMultiplier);
    }

    private static EnemyHealth ResolveReflectTarget(Collider2D col)
    {
        var projectile = col.GetComponentInParent<Enemies.ProjectileScripts.Projectile>();
        if (projectile != null)
        {
            if (projectile.Owner == null) return null;
            EnemyHealth ownerHealth = projectile.Owner.GetComponentInParent<EnemyHealth>();
            return ownerHealth != null ? ownerHealth : projectile.Owner.root.GetComponentInChildren<EnemyHealth>();
        }
        if (col.transform.root.TryGetComponent(out EnemyHealth rootHealth)) return rootHealth;
        return col.GetComponentInParent<EnemyHealth>();
    }

    private void TryReflectDmg(SecondaryGemBehaviourDefinition def, Collider2D col, float incomingDamage)
    {
        if (col == null) return;
        EnemyHealth enemyHealth = ResolveReflectTarget(col);
        if (enemyHealth == null) return;
        AttackContext context = new AttackContext { BaseAttackDamage = incomingDamage, DamageType = EDamageType.Reflect };
        def.Modify(ref context, EquippedGem);
        context.BaseAttackDamage *= GetDefenseReflectMultiplier();
        enemyHealth.ApplyHit(Mathf.Max(1, Mathf.RoundToInt(context.BaseAttackDamage)), context);
    }
}