using System.Collections;
using UnityEngine;

// All player visual FX: particles, glows, flashes and tints. Owned by PlayerAnimation.
public class PlayerVisualFx : MonoBehaviour
{
    private Player player;
    private SpriteRenderer sr;
    private Color ogColor;

    [Header("particle prefabs")]
    [SerializeField] private ParticleSystem wallSlideParticleSystem;
    [SerializeField] private ParticleSystem[] wallSlideExtraParticleSystems;
    [SerializeField] private ParticleSystem skillChargeParticleSystem;

    [Header("Skill Charge Glow")]
    [SerializeField] private Color chargeColorStart = Color.cyan;
    [SerializeField] private Color chargeColorEnd = Color.yellow;
    [SerializeField] private string chargeGlowProperty = "_Intensity";
    [SerializeField, Min(0f)] private float chargeGlowStart = 1f;
    [SerializeField, Min(0f)] private float chargeGlowEnd = 4f;

    private ParticleSystemRenderer skillChargeRenderer;
    private MaterialPropertyBlock chargeGlowBlock;
    private int chargeGlowPropertyId;
    private float chargeBaseAlpha = 1f;

    [Header("Plunge Land Effect")]
    [SerializeField] private string plungeLandEffect = "JumpDust";

    [Header("Healing Effect")]
    [SerializeField] private ParticleSystem healingParticleSystem;
    [SerializeField, Min(0f)] private float healingEffectDuration = 1f;
    [SerializeField] private bool ignoreRespawnRefill = true;
    private Coroutine healingEffectRoutine;
    private float lastHealth;
    private bool hasLastHealth;

    [Header("Attack Glow")]
    [SerializeField] private MultiplyOutline attackGlowOutline;
    [SerializeField] private MultiplyOutline.GlowStyle[] comboGlows =
    {
        new MultiplyOutline.GlowStyle(),
        new MultiplyOutline.GlowStyle(),
        new MultiplyOutline.GlowStyle()
    };
    [SerializeField] private MultiplyOutline.GlowStyle skillGlow = new MultiplyOutline.GlowStyle();
    [SerializeField] private MultiplyOutline.GlowStyle plungeGlow = new MultiplyOutline.GlowStyle();
    [SerializeField] private MultiplyOutline.GlowStyle chargeGlow = new MultiplyOutline.GlowStyle();
    [SerializeField] private bool chargeGlowUsesChargeColor = true;
    [SerializeField] private bool chargeGlowRamps = true;
    [SerializeField, Range(0f, 10f)] private float chargeGlowFullIntensity = 4f;
    [SerializeField] private bool heldSkillUsesChargeColor = true;
    private readonly MultiplyOutline.GlowStyle heldSkillGlowRuntime = new MultiplyOutline.GlowStyle();
    private readonly MultiplyOutline.GlowStyle chargeGlowRuntime = new MultiplyOutline.GlowStyle();

    [Header("Flash")]
    [SerializeField] private HitFlash hitFlash;
    [SerializeField, ColorUsage(false, true)] private Color hitFlashColor = new Color(2f, 0.3f, 0.3f, 1f);
    [SerializeField, ColorUsage(false, true)] private Color parryFlashColor = new Color(0.3f, 2f, 0.6f, 1f);
    [SerializeField, ColorUsage(false, true)] private Color healFlashColor = new Color(0.4f, 1.5f, 2f, 1f);
    private Coroutine flashColorCoroutine;
    private bool wasInvulnerable;

    private void Awake()
    {
        player = GetComponentInParent<Player>();
        if (sr == null)
        {
            sr = GetComponentInParent<SpriteRenderer>();
            if (sr != null) ogColor = sr.color;
        }

        chargeGlowBlock = new MaterialPropertyBlock();
        chargeGlowPropertyId = Shader.PropertyToID(chargeGlowProperty);

        if (wallSlideParticleSystem == null)
        {
            Transform t = transform.Find("WallSlide");
            if (t != null) wallSlideParticleSystem = t.GetComponent<ParticleSystem>();
        }
        if (skillChargeParticleSystem == null)
        {
            Transform t = transform.Find("SkillCharge");
            if (t != null) skillChargeParticleSystem = t.GetComponent<ParticleSystem>();
        }
        if (healingParticleSystem == null && player != null)
        {
            foreach (ParticleSystem ps in player.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (ps.name == "HealingEffect") { healingParticleSystem = ps; break; }
            }
        }
        if (skillChargeParticleSystem != null)
        {
            skillChargeRenderer = skillChargeParticleSystem.GetComponent<ParticleSystemRenderer>();
            chargeBaseAlpha = skillChargeParticleSystem.main.startColor.color.a;
        }
    }

    private void Start()
    {
        if (player != null && player.Stats != null)
            player.Stats.OnHealthChanged += HandleHealthChanged;
    }

    private void OnDestroy()
    {
        if (player != null && player.Stats != null)
            player.Stats.OnHealthChanged -= HandleHealthChanged;
    }

    // Per-frame visuals driven by PlayerAnimation.LateUpdate.
    public void UpdateVisuals()
    {
        if (player == null) return;
        HandleInvulnerabilityVisuals();
        HandleWallSlideVisuals();
        HandleSkillChargeVisuals();
        HandleAttackGlow();
    }

    public void StopAllEffects()
    {
        SetAttackGlow(null);
        if (wallSlideParticleSystem != null)
            wallSlideParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        SetWallSlideExtras(false);
        if (skillChargeParticleSystem != null)
            skillChargeParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        if (healingEffectRoutine != null) StopHealingEffect();
    }

    #region Healing
    private void HandleHealthChanged(float current, float max)
    {
        if (!hasLastHealth) { lastHealth = current; hasLastHealth = true; return; }
        bool gained = current > lastHealth;
        bool respawnRefill = ignoreRespawnRefill && lastHealth <= 0f;
        lastHealth = current;
        if (gained && !respawnRefill) PlayHealingEffect();
    }

    public void PlayHealingEffect()
    {
        if (healingParticleSystem == null) return;
        if (!healingParticleSystem.isEmitting) healingParticleSystem.Play(true);
        if (healingEffectRoutine != null) StopCoroutine(healingEffectRoutine);
        healingEffectRoutine = StartCoroutine(StopHealingEffectAfter(healingEffectDuration));
    }

    private IEnumerator StopHealingEffectAfter(float duration)
    {
        yield return new WaitForSeconds(duration);
        StopHealingEffect();
    }

    private void StopHealingEffect()
    {
        if (healingEffectRoutine != null) { StopCoroutine(healingEffectRoutine); healingEffectRoutine = null; }
        if (healingParticleSystem != null)
            healingParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }
    #endregion

    #region Attack glow
    private void HandleAttackGlow()
    {
        if (player.CombatController == null) return;
        PlayerCombatController combat = player.CombatController;
        MultiplyOutline.GlowStyle style = null;

        if (combat.IsPlunging) style = plungeGlow;
        else if (combat.IsSkilling) style = combat.IsHeldSkillActive && heldSkillUsesChargeColor ? HeldSkillGlow(combat) : skillGlow;
        else if (combat.IsChargeInputHeld) style = ChargeGlow(combat);
        else if (combat.IsAttacking) style = ComboGlow(combat.CurrentComboIndex);

        SetAttackGlow(style);
    }

    private MultiplyOutline.GlowStyle HeldSkillGlow(PlayerCombatController combat)
    {
        if (skillGlow == null) return null;
        float progress = combat.HeldSkillRamp;
        Color color = Color.Lerp(chargeColorStart, chargeColorEnd, progress);
        color.a = 1f;
        heldSkillGlowRuntime.enabled = skillGlow.enabled;
        heldSkillGlowRuntime.color = color;
        heldSkillGlowRuntime.intensity = chargeGlowRamps
            ? Mathf.Lerp(skillGlow.intensity, chargeGlowFullIntensity, progress)
            : skillGlow.intensity;
        heldSkillGlowRuntime.checkerLow = skillGlow.checkerLow;
        heldSkillGlowRuntime.checkerSize = skillGlow.checkerSize;
        return heldSkillGlowRuntime;
    }

    private MultiplyOutline.GlowStyle ChargeGlow(PlayerCombatController combat)
    {
        if (chargeGlow == null) return null;
        float maxDur = Mathf.Max(0.01f, combat.ChargingSkillMaxDur);
        float progress = Mathf.Clamp01(combat.ChargingSkillTimer / maxDur);
        Color color = chargeGlow.color;
        if (chargeGlowUsesChargeColor)
        {
            color = Color.Lerp(chargeColorStart, chargeColorEnd, progress);
            color.a = 1f;
        }
        chargeGlowRuntime.enabled = chargeGlow.enabled;
        chargeGlowRuntime.color = color;
        chargeGlowRuntime.intensity = chargeGlowRamps
            ? Mathf.Lerp(chargeGlow.intensity, chargeGlowFullIntensity, progress)
            : chargeGlow.intensity;
        chargeGlowRuntime.checkerLow = chargeGlow.checkerLow;
        chargeGlowRuntime.checkerSize = chargeGlow.checkerSize;
        return chargeGlowRuntime;
    }

    private MultiplyOutline.GlowStyle ComboGlow(int comboIndex)
    {
        if (comboGlows == null || comboGlows.Length == 0) return null;
        return comboGlows[Mathf.Clamp(comboIndex - 1, 0, comboGlows.Length - 1)];
    }

    private void SetAttackGlow(MultiplyOutline.GlowStyle style)
    {
        if (attackGlowOutline == null)
        {
            if (sr != null) attackGlowOutline = sr.GetComponent<MultiplyOutline>();
            if (attackGlowOutline == null) attackGlowOutline = GetComponentInParent<MultiplyOutline>();
            if (attackGlowOutline == null) return;
        }
        attackGlowOutline.SetColorGlow(style);
    }
    #endregion

    #region Flash & tint
    public void FlashRedOnHit(Color? flashColor = null)
    {
        if (ResolveHitFlash() != null) { hitFlash.Flash(flashColor ?? hitFlashColor); return; }
        StartFlashColor(flashColor ?? Color.red, 0.1f);
    }

    public void FlashOnHeal()
    {
        if (ResolveHitFlash() != null) hitFlash.Flash(healFlashColor);
    }

    public void FlashGreenOnParrySuccess()
    {
        if (ResolveHitFlash() != null) hitFlash.Flash(parryFlashColor);
        else StartFlashColor(Color.green, 0.15f);

        Collider2D playerCollider = player.GetComponent<Collider2D>();
        Vector2 spawnPosition = transform.position;
        if (playerCollider != null)
        {
            Bounds bounds = playerCollider.bounds;
            Vector2 center = bounds.center;
            float randomX = Random.Range(0.4f, 0.7f);
            float facingDir = player.Controller != null ? player.Controller.FacingDirection : 1f;
            float horizontalOffset = (bounds.extents.x + randomX) * facingDir;
            float randomY = Random.Range(-bounds.extents.y + 0.7f, bounds.extents.y - 0.7f);
            spawnPosition = new Vector2(center.x + horizontalOffset, center.y + randomY);
        }
        PSpawner.Spawn("spark", spawnPosition);
        CamControls.Shake(0.15f, 0.3f);
    }

    private HitFlash ResolveHitFlash()
    {
        if (hitFlash == null && sr != null) hitFlash = sr.GetComponent<HitFlash>();
        return hitFlash;
    }

    private void StartFlashColor(Color flashColor, float duration)
    {
        if (sr == null) return;
        if (flashColorCoroutine != null) StopCoroutine(flashColorCoroutine);
        flashColorCoroutine = StartCoroutine(FlashColorRoutine(flashColor, duration));
    }

    private IEnumerator FlashColorRoutine(Color flashColor, float duration)
    {
        sr.color = flashColor;
        yield return new WaitForSeconds(duration);
        sr.color = ogColor;
        flashColorCoroutine = null;
    }

    private void HandleInvulnerabilityVisuals()
    {
        if (sr == null || player == null || player.Controller == null) return;
        bool isInvuln = player.Controller.IsNeutralDashInvulnerable;
        if (flashColorCoroutine != null) return;
        if (isInvuln)
        {
            Color invulnColor = ogColor;
            invulnColor.a = 0.5f;
            sr.color = invulnColor;
            wasInvulnerable = true;
        }
        else if (wasInvulnerable)
        {
            sr.color = ogColor;
            wasInvulnerable = false;
        }
    }
    #endregion

    #region Wall slide
    private void HandleWallSlideVisuals()
    {
        if (player.Controller == null) return;
        bool isWallSliding = player.Controller.IsWallSliding;
        SetWallSlideExtras(isWallSliding);
        if (wallSlideParticleSystem == null) return;
        if (isWallSliding)
        {
            if (!wallSlideParticleSystem.isEmitting) wallSlideParticleSystem.Play();
        }
        else if (wallSlideParticleSystem.isEmitting)
            wallSlideParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    public void StopWallSlideEffect()
    {
        if (wallSlideParticleSystem != null && wallSlideParticleSystem.isEmitting)
            wallSlideParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        SetWallSlideExtras(false);
    }

    private void SetWallSlideExtras(bool active)
    {
        if (wallSlideExtraParticleSystems == null) return;
        foreach (ParticleSystem ps in wallSlideExtraParticleSystems)
        {
            if (ps == null) continue;
            if (active) { if (!ps.isEmitting) ps.Play(); }
            else if (ps.isEmitting) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }
    #endregion

    #region Skill charge
    private void HandleSkillChargeVisuals()
    {
        if (skillChargeParticleSystem == null || player.CombatController == null) return;
        bool isCharging = player.CombatController.IsChargeInputHeld;
        if (isCharging)
        {
            if (!skillChargeParticleSystem.isEmitting) skillChargeParticleSystem.Play();
            float maxDur = Mathf.Max(0.01f, player.CombatController.ChargingSkillMaxDur);
            float progress = Mathf.Clamp01(player.CombatController.ChargingSkillTimer / maxDur);
            var main = skillChargeParticleSystem.main;
            main.simulationSpeed = Mathf.Lerp(1f, 4f, progress);
            Color chargeColor = Color.Lerp(chargeColorStart, chargeColorEnd, progress);
            chargeColor.a = chargeBaseAlpha;
            main.startColor = chargeColor;
            var emission = skillChargeParticleSystem.emission;
            emission.rateOverTime = Mathf.Lerp(1f, 25f, progress);
            SetChargeGlow(Mathf.Lerp(chargeGlowStart, chargeGlowEnd, progress));
        }
        else
            skillChargeParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    private void SetChargeGlow(float intensity)
    {
        if (skillChargeRenderer == null) return;
        skillChargeRenderer.GetPropertyBlock(chargeGlowBlock);
        chargeGlowBlock.SetFloat(chargeGlowPropertyId, intensity);
        skillChargeRenderer.SetPropertyBlock(chargeGlowBlock);
    }
    #endregion

    #region Spawn effects
    public void TriggerSpinSkillEffect() => PSpawner.Spawn("SwordAOE", transform.position, null, transform);

    public void TriggerJumpEffect(bool isWallJump, float wallDir = 0f)
    {
        if (player == null || player.Controller == null) return;
        Vector2 spawnPosition;
        Vector2 normal = player.Controller.CurrentSurfaceNormal;
        if (isWallJump) spawnPosition = player.Controller.LastHitPoint;
        else
        {
            Collider2D playerCollider = player.GetComponent<Collider2D>();
            spawnPosition = playerCollider != null
                ? new Vector2(playerCollider.bounds.center.x, playerCollider.bounds.min.y)
                : Vector2.zero;
        }
        if (spawnPosition == Vector2.zero)
        {
            spawnPosition = transform.position;
            normal = isWallJump ? new Vector2(-wallDir, 0f) : Vector2.up;
        }
        float angle = NormalToAngle(normal);
        PSpawner.Spawn("JumpDust", spawnPosition, Quaternion.Euler(0f, 0f, angle));
    }

    public void TriggerJumpEffectAt(Vector2 position, Vector2 normal)
    {
        float angle = NormalToAngle(normal);
        PSpawner.Spawn("JumpDust", position, Quaternion.Euler(0f, 0f, angle));
    }

    public void TriggerDashEffect()
    {
        if (player == null || player.Controller == null) return;
        bool isDirectionalDash = player.Controller.IsDirectionalDash;
        float dashDirection = isDirectionalDash ? player.Controller.FacingDirection : -player.Controller.FacingDirection;
        Collider2D playerCollider = player.GetComponent<Collider2D>();
        Vector2 spawnPosition = transform.position;
        if (playerCollider != null)
        {
            Bounds bounds = playerCollider.bounds;
            float horizontalOffset = bounds.extents.x + 0.1f;
            spawnPosition = new Vector2(bounds.center.x - dashDirection * horizontalOffset, bounds.min.y);
        }
        ParticleSystem dashEffect = PSpawner.Spawn("DustDashEffect", spawnPosition);
        ApplyFlipX(dashEffect, dashDirection > 0f);
    }

    public void TriggerTurnDustEffect(int newFacingDirection)
    {
        if (player == null) return;
        Collider2D playerCollider = player.GetComponent<Collider2D>();
        Vector2 spawnPosition = transform.position;
        if (playerCollider != null)
        {
            Bounds bounds = playerCollider.bounds;
            float offsetX = newFacingDirection > 0 ? 0.5f : -0.5f;
            spawnPosition = new Vector2(bounds.center.x + offsetX, bounds.min.y);
        }
        ParticleSystem turnDust = PSpawner.Spawn("TurnDust", spawnPosition);
        ApplyFlipX(turnDust, newFacingDirection <= 0);
    }

    public void TriggerLandingEffect()
    {
        if (player == null || player.Controller == null) return;
        Vector2 groundPoint = player.Controller.LastHitPoint;
        Collider2D playerCollider = player.GetComponent<Collider2D>();
        Vector2 spawnPosition = new Vector2(playerCollider.bounds.center.x, groundPoint.y);
        Vector2 normal = player.Controller.CurrentSurfaceNormal;
        float angle = NormalToAngle(normal);
        PSpawner.Spawn("JumpDust", spawnPosition, Quaternion.Euler(0f, 0f, angle));
    }

    public void TriggerPlungeLandEffect()
    {
        if (player == null || player.Controller == null || string.IsNullOrEmpty(plungeLandEffect)) return;
        Collider2D playerCollider = player.GetComponent<Collider2D>();
        Vector2 groundPoint = player.Controller.LastHitPoint;
        float x = playerCollider != null ? playerCollider.bounds.center.x : transform.position.x;
        Vector2 normal = player.Controller.CurrentSurfaceNormal;
        float angle = NormalToAngle(normal);
        PSpawner.Spawn(plungeLandEffect, new Vector2(x, groundPoint.y), Quaternion.Euler(0f, 0f, angle));
    }
    #endregion

    #region Helpers
    private static float NormalToAngle(Vector2 normal) => Mathf.Atan2(normal.y, -normal.x) * Mathf.Rad2Deg - 90f;

    private static void ApplyFlipX(ParticleSystem fx, bool flip)
    {
        if (fx == null) return;
        Vector3 scale = fx.transform.localScale;
        scale.x = flip ? -Mathf.Abs(scale.x) : Mathf.Abs(scale.x);
        fx.transform.localScale = scale;
    }
    #endregion
}