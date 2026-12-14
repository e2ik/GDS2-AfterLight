using System.Collections;
using UnityEngine;

[CreateAssetMenu(fileName = "ProjectileGem", menuName = "Primary Gems/ProjectileGem")]
public class ProjectileGem : PrimaryGemBehaviourDefinition
{
    [SerializeField] GameObject projectilePrefab;
    [SerializeField] float lifeTime;
    [SerializeField] float flySpeedMultiplier;
    [SerializeField] private float spawnDelay = 0f;

    public override void Execute(AttackContext context, float baseDamage, float chargeAmount = 0)
    {
        AudioManager.PlaySFX(skillEvent);
        context.Runner.StartCoroutine(DelayedFire(context, baseDamage));
    }

    private IEnumerator DelayedFire(AttackContext context, float baseDamage)
    {
        if (spawnDelay > 0f)
            yield return new WaitForSeconds(spawnDelay);

        int facing = context.PlayerController != null ? context.PlayerController.FacingDirection : 1;
        Vector2 velocity = new Vector2(facing, 0f) * flySpeedMultiplier;

        float skillDamage = baseDamage * (SkillDamageModifier + context.SkillModifierBonus);

        GameObject projectile = Instantiate(
            projectilePrefab,
            context.OriginPoint,
            Quaternion.Euler(0, 0, facing == 1 ? 90 : -90)
        );

        PlayerProjectileBase projectileScript = projectile.GetComponent<PlayerSkillProjectile>();
        projectileScript.Launch(context.OriginPoint, velocity, (int)skillDamage, context);
    }
}