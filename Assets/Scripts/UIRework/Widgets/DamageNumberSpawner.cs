using System.Collections.Generic;
using Enemies;
using UnityEngine;

public class DamageNumberSpawner : MonoBehaviour
{
    [SerializeField] private DamageNumber damageNumberPrefab;
    [SerializeField] private Vector3 spawnOffset = new Vector3(0f, 1f, 0f);
    [SerializeField] private float randomSpawnRangeX = 0.5f;

    [Header("Resisted")]
    [SerializeField] private bool showResisted = true;
    [SerializeField] private Vector3 resistedOffset = new Vector3(0f, 0.45f, 0f);

    [Header("Combo")]
    [SerializeField] private bool showCombo = true;
    [SerializeField, Min(1)] private int minComboToShow = 2;
    [SerializeField] private Vector3 comboOffset = new Vector3(0f, 0.8f, 0f);

    [Header("Blocked")]
    [SerializeField] private bool showBlocked = true;
    [SerializeField] private Vector3 blockedOffset = new Vector3(0f, 0.45f, 0f);

    [Header("Dodge")]
    [SerializeField] private bool showDodges = true;
    [SerializeField, Min(0f)] private float dodgeCooldown = 0.25f;

    [Header("Player Popups")]
    [SerializeField] private Vector3 playerSpawnOffset = new Vector3(0f, 1.5f, 0f);
    [SerializeField] private bool showRollTiers = true;
    [SerializeField, Min(0f)] private float rollTierCooldown = 0.15f;

    private ERollTier lastRollTier = ERollTier.None;
    private float lastDodgeTime = float.NegativeInfinity;
    private bool lastDodgeWasPerfect;
    private float lastRollTierTime = float.NegativeInfinity;

    private readonly Stack<DamageNumber> pool = new Stack<DamageNumber>();

    private void OnEnable()
    {
        if (Services.TryGet(out EventBus bus))
        {
            bus.Subscribe<EnemyDamaged>(Spawn);
            bus.Subscribe<AttackDodged>(SpawnDodge);
        }
    }

    private void OnDisable()
    {
        if (Services.TryGet(out EventBus bus))
        {
            bus.Unsubscribe<EnemyDamaged>(Spawn);
            bus.Unsubscribe<AttackDodged>(SpawnDodge);
        }
    }

    private Vector3 RandomOffset() => new Vector3(Random.Range(-randomSpawnRangeX, randomSpawnRangeX), 0f, 0f);

    private DamageNumber SpawnNumber(Vector3 position)
    {
        DamageNumber number = null;
        while (pool.Count > 0)
        {
            number = pool.Pop();
            if (number != null) break;
        }

        if (number == null)
        {
            number = Instantiate(damageNumberPrefab);
            number.OnFinished += Return;
        }

        number.gameObject.SetActive(true);
        number.transform.position = position;
        return number;
    }

    private void Return(DamageNumber number)
    {
        number.gameObject.SetActive(false);
        pool.Push(number);
    }

    private void Spawn(EnemyDamaged evt)
    {
        if (damageNumberPrefab == null) return;

        DamageInfo info = evt.Info;

        Vector3 position = info.Position + spawnOffset + RandomOffset();
        DamageNumber number = SpawnNumber(position);
        number.Show(info);

        if (showCombo && info.ComboIndex >= minComboToShow && info.DamageType == EDamageType.Base
            && damageNumberPrefab.HasComboLabel(info.ComboIndex))
        {
            DamageNumber combo = SpawnNumber(position + comboOffset);
            combo.ShowCombo(info);
        }

        if (showBlocked && info.Blocked > 0)
        {
            DamageNumber blocked = SpawnNumber(position + blockedOffset);
            blocked.ShowBlocked(info);
        }

        if (showResisted && info.Resisted > 0)
        {
            DamageNumber resisted = SpawnNumber(position + resistedOffset);
            resisted.ShowResisted(info);
        }

        if (showRollTiers && info.HasRoll && (info.DamageType == EDamageType.Base || info.DamageType == EDamageType.Skill))
            SpawnRollTier(info.RollTier);
    }

    private bool TryGetPlayerPosition(out Vector3 position)
    {
        if (!Services.TryGet<IPlayerService>(out IPlayerService playerService))
        {
            position = Vector3.zero;
            return false;
        }

        Player player = playerService.Current;
        position = player != null ? player.transform.position + playerSpawnOffset + RandomOffset() : Vector3.zero;
        return player != null;
    }

    private void SpawnRollTier(ERollTier tier)
    {
        if (!DamageNumber.HasRollText(tier)) return;
        if (tier == lastRollTier && Time.time - lastRollTierTime < rollTierCooldown) return;
        if (!TryGetPlayerPosition(out Vector3 position)) return;

        lastRollTier = tier;
        lastRollTierTime = Time.time;

        DamageNumber number = SpawnNumber(position);
        number.ShowRollTier(tier);
    }

    private void SpawnDodge(AttackDodged evt)
    {
        bool isPerfect = evt.IsPerfect;
        if (!showDodges || damageNumberPrefab == null) return;

        bool onCooldown = Time.time - lastDodgeTime < dodgeCooldown;
        if (onCooldown && (lastDodgeWasPerfect || !isPerfect)) return;

        if (!TryGetPlayerPosition(out Vector3 position)) return;

        lastDodgeTime = Time.time;
        lastDodgeWasPerfect = isPerfect;

        DamageNumber number = SpawnNumber(position);
        number.ShowDodge(isPerfect);
    }
}
