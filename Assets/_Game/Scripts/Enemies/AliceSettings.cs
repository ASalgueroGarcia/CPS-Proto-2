using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Summonable enemy entry configured on <see cref="AliceSettings"/>.
/// Mini-bosses are forbidden by the GDD and skipped automatically.
/// </summary>
[Serializable]
public struct AliceSummonEntry
{
    public string id;
    public GameObject prefab;
    [Min(1)] public int cost;
    [Range(1, 2)] public int minStage;
    public bool isMiniBoss;

    public AliceSummonSpec ToSpec() => new AliceSummonSpec
    {
        id = id,
        cost = Mathf.Max(1, cost),
        minStage = Mathf.Clamp(minStage, 1, 2),
        isMiniBoss = isMiniBoss
    };
}

/// <summary>
/// Tunable parameters for the two-stage Alice in Wonderland boss fight.
/// </summary>
[CreateAssetMenu(fileName = "AliceSettings", menuName = "Enemies/Alice Settings")]
public sealed class AliceSettings : ScriptableObject
{
    [Header("Health & Phase Transition")]
    [Min(1f)] public float maxHealth = 100f;
    [Range(0.1f, 0.9f), Tooltip("Stage 2 starts once health drops to or below this fraction of maxHealth.")]
    public float stage2HealthRatio = 0.5f;
    [Min(0.1f), Tooltip("Duration of the pastry-eating growth sequence into Stage 2.")]
    public float stageTransitionDuration = 1.6f;
    [Min(1f), Tooltip("Additional visual scale multiplier applied on Stage 2 big model.")]
    public float stage2ScaleMultiplier = 1f;

    [Header("Awareness & Intro")]
    [Min(1f)] public float detectionRange = 18f;
    [Min(0.1f)] public float initialAnimationDuration = 1.1f;
    [Min(30f)] public float rotationSpeedDegPerSec = 540f;

    [Header("Movement & Body Slam")]
    [Min(0.5f), Tooltip("Stage 1 chase speed (calibrated slightly above PlayerConfig.speed = 14).")]
    public float stage1MoveSpeed = 14.5f;
    [Min(0.5f), Tooltip("Stage 2 chase speed.")]
    public float stage2MoveSpeed = 17f;
    [Min(0.2f)] public float stoppingDistance = 0.9f;
    [Min(0f)] public float bodySlamDamage = 5f;
    [Min(0.2f)] public float bodySlamRadius = 1.5f;
    [Min(0.1f)] public float bodySlamHitCooldown = 0.65f;

    [Header("Scythe (Light Attack — Stage 1 & 2)")]
    [Min(0f)] public float scytheDamage = 10f;
    [Min(0.5f)] public float scytheRange = 2.8f;
    [Range(30f, 360f)] public float scytheArcDegrees = 180f;
    [Min(0.1f)] public float scytheCooldown = 1.8f;
    [Min(0.05f)] public float scytheAnticipation = 0.45f;
    [Min(0.05f)] public float scytheSwingDuration = 0.25f;
    [Min(0.05f)] public float scytheRecovery = 0.4f;
    [Min(0f)] public float scytheLungeSpeed = 10f;

    [Header("Tea Gun (Stage 1 Ranged Attack)")]
    [Min(0f)] public float teaGunDamage = 5f;
    [Min(0.2f)] public float teaGunTickInterval = 2f;
    [Min(1f)] public float teaGunReach = 10f;
    [Min(0.5f)] public float teaGunDuration = 5f;
    [Min(0.5f)] public float teaGunRecharge = 5f;
    [Min(0.05f)] public float teaGunAnticipation = 0.5f;
    [Min(0.05f)] public float teaGunRecovery = 0.35f;
    [Min(0f), Tooltip("Rotation rate while firing Tea Gun (deg/sec). GDD default is slow static tracking (3 deg/s).")]
    public float teaGunRotationDegPerSec = 3f;
    [Min(0.05f)] public float teaGunBeamRadius = 0.35f;

    [Header("Slamming (Stage 2 Heavy Attack)")]
    [Min(0f)] public float slamLeadTime;
    [Min(0f)] public float slamDamage = 20f;
    [Min(1f), Tooltip("Charge speed during the 1s Slam anticipation.")]
    public float slamChargeSpeed = 8f;
    [Min(1f)] public float slamTriggerRange = 11f;
    [Min(0.1f)] public float slamAnticipation = 1f;
    [Min(0.5f)] public float slamAoERadius = 3f;
    [Min(0.2f)] public float slamCooldown = 4.5f;
    [Min(0.1f)] public float slamRecovery = 1.1f;
    [Min(0f)] public float slamKnockbackForce = 7f;

    [Header("Summoning (Stage 1 & Stage 2)")]
    [Min(1f)] public float stage1SummonInterval = 12f;
    [Min(1f)] public float stage2SummonInterval = 8f;
    [Range(0f, 1f)] public float stage2SummonChance = 0.75f;
    [Min(0.05f)] public float summonWaitTickDuration = 0.4f;
    [Min(1)] public int summonMaxWaits = 2;
    [Min(0.1f)] public float summonAnimDuration = 0.85f;
    [Min(1)] public int summonBudgetStage1 = 3;
    [Min(1)] public int summonBudgetStage2 = 4;
    [Min(1)] public int maxAliveSummons = 4;
    [Min(0.5f)] public float summonSpawnMinRadius = 2.5f;
    [Min(1f)] public float summonSpawnMaxRadius = 6f;
    public List<AliceSummonEntry> summonPool = new List<AliceSummonEntry>();

    [Header("Floorboard Burrow Teleport (Stage 2)")]
    [Min(1f), Tooltip("Damage taken during Slamming + Recovery that triggers Floorboard Burrow escape.")]
    public float panicTeleportDamageThreshold = 15f;
    [Min(1f)] public float teleportSearchRadius = 10f;
    [Min(1f)] public float teleportMoveSpeed = 8f;
    [Min(0.05f)] public float digDuration = 0.45f;
    [Min(0.05f)] public float emergeDuration = 0.45f;
    [Min(0.2f)] public float maxBurrowTravelDuration = 2.5f;

    [Header("Death")]
    [Min(0.1f)] public float deathDuration = 1.5f;

    /// <summary>Converts these asset tunables into a pure-C# config struct for <see cref="AliceStateMachine"/>.</summary>
    public AliceStateMachineConfig ToStateMachineConfig() => new AliceStateMachineConfig
    {
        maxHealth = maxHealth,
        stage2HealthRatio = stage2HealthRatio,
        initialAnimationDuration = initialAnimationDuration,
        stageTransitionDuration = stageTransitionDuration,
        scytheRange = scytheRange,
        scytheCooldown = scytheCooldown,
        scytheAnticipation = scytheAnticipation,
        scytheSwingDuration = scytheSwingDuration,
        scytheRecovery = scytheRecovery,
        teaGunReach = teaGunReach,
        teaGunDuration = teaGunDuration,
        teaGunTickInterval = teaGunTickInterval,
        teaGunRecharge = teaGunRecharge,
        teaGunAnticipation = teaGunAnticipation,
        teaGunRecovery = teaGunRecovery,
        slamTriggerRange = slamTriggerRange,
        slamAnticipation = slamAnticipation,
        slamRecovery = slamRecovery,
        slamCooldown = slamCooldown,
        panicTeleportDamageThreshold = panicTeleportDamageThreshold,
        digDuration = digDuration,
        emergeDuration = emergeDuration,
        maxBurrowTravelDuration = maxBurrowTravelDuration,
        stage1SummonInterval = stage1SummonInterval,
        stage2SummonInterval = stage2SummonInterval,
        stage2SummonChance = stage2SummonChance,
        summonWaitTickDuration = summonWaitTickDuration,
        summonMaxWaits = summonMaxWaits,
        summonAnimDuration = summonAnimDuration
    };
}
