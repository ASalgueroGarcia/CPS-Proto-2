using System;
using System.Collections.Generic;

public enum AliceStage
{
    Stage1 = 1,
    Stage2 = 2
}

public enum AlicePhase
{
    Idle,
    InitialAnimation,
    Seeking,
    ScytheAttack,
    TeaGunAttack,
    SlammingAttack,
    Summoning,
    StageTransition,
    Teleporting,
    Dead
}

public enum AliceAttackSubPhase
{
    None,
    Anticipation,
    Active,
    Recovery,
    WaitingForTimer,
    BurrowDigging,
    BurrowMoving,
    BurrowEmerging
}

[Flags]
public enum AliceEventFlags
{
    None = 0,
    EnteredInitialAnimation = 1 << 0,
    StartedSummonWait = 1 << 1,
    ExecutedSummon = 1 << 2,
    StartedScytheAnticipation = 1 << 3,
    ExecutedScytheSwing = 1 << 4,
    StartedTeaGunAnticipation = 1 << 5,
    StartedTeaGunBeam = 1 << 6,
    TeaGunTickDamage = 1 << 7,
    StartedSlamCharge = 1 << 8,
    ExecutedSlamImpact = 1 << 9,
    StartedStage2Transition = 1 << 10,
    CompletedStage2Transition = 1 << 11,
    StartedTeleportDig = 1 << 12,
    StartedTeleportMove = 1 << 13,
    StartedTeleportEmerge = 1 << 14,
    Died = 1 << 15
}

public struct AliceSummonSpec
{
    public string id;
    public int cost;
    public int minStage;
    public bool isMiniBoss;
}

public struct AliceStateMachineConfig
{
    public float maxHealth;
    public float stage2HealthRatio;
    public float initialAnimationDuration;
    public float stageTransitionDuration;
    public float scytheRange;
    public float scytheCooldown;
    public float scytheAnticipation;
    public float scytheSwingDuration;
    public float scytheRecovery;
    public float teaGunReach;
    public float teaGunDuration;
    public float teaGunTickInterval;
    public float teaGunRecharge;
    public float teaGunAnticipation;
    public float teaGunRecovery;
    public float slamTriggerRange;
    public float slamAnticipation;
    public float slamRecovery;
    public float slamCooldown;
    public float panicTeleportDamageThreshold;
    public float digDuration;
    public float emergeDuration;
    public float maxBurrowTravelDuration;
    public float stage1SummonInterval;
    public float stage2SummonInterval;
    public float stage2SummonChance;
    public float summonWaitTickDuration;
    public int summonMaxWaits;
    public float summonAnimDuration;
}

public struct AliceTickInput
{
    public float deltaTime;
    public float distanceToPlayer;
    public float currentHealth;
    public float maxHealth;
    public bool hasLineOfSight;
    public bool playerInSight;
    public bool teleportArrived;
    public float random01;
}

/// <summary>
/// Pure-C# two-stage state machine for Alice in Wonderland.
/// Encodes both behaviour-tree stages plus the Stage 1 -> Stage 2 health gate
/// with zero per-frame allocations so all rules can be EditMode-verified.
/// </summary>
public sealed partial class AliceStateMachine
{
    private readonly AliceStateMachineConfig _config;

    private float _subPhaseTimer;
    private float _teaGunTickTimer;
    private float _summonTimer;
    private float _scytheCooldownRemaining;
    private float _teaGunCooldownRemaining;
    private float _slamCooldownRemaining;
    private float _slamWindowDamageTaken;
    private int _summonWaitCount;
    private bool _forceNextSummon;

    public AliceStage Stage { get; private set; } = AliceStage.Stage1;
    public AlicePhase Phase { get; private set; } = AlicePhase.Idle;
    public AliceAttackSubPhase SubPhase { get; private set; } = AliceAttackSubPhase.None;

    public bool IsInvulnerable =>
        Phase == AlicePhase.StageTransition ||
        (Phase == AlicePhase.Teleporting && SubPhase == AliceAttackSubPhase.BurrowMoving);

    public float SubPhaseNormalized => ComputeSubPhaseNormalized();

    public AliceStateMachine(AliceStateMachineConfig config)
    {
        _config = config;
        if (_config.maxBurrowTravelDuration <= 0f)
            _config.maxBurrowTravelDuration = 2.5f;
    }

    public void NotifyDamageTaken(float amount)
    {
        if (amount <= 0f) return;
        if (Phase == AlicePhase.SlammingAttack && SubPhase == AliceAttackSubPhase.Recovery)
            _slamWindowDamageTaken += amount;
    }

    public AliceEventFlags ForceKill()
    {
        if (Phase == AlicePhase.Dead) return AliceEventFlags.None;
        Phase = AlicePhase.Dead;
        SubPhase = AliceAttackSubPhase.None;
        return AliceEventFlags.Died;
    }

    public void ForceEnterSummonCheckForTest()
    {
        _forceNextSummon = false;
        Phase = AlicePhase.Summoning;
        SubPhase = AliceAttackSubPhase.WaitingForTimer;
        _subPhaseTimer = 0f;
        _summonWaitCount = 0;
    }

    public AliceEventFlags Tick(in AliceTickInput input)
    {
        if (Phase == AlicePhase.Dead)
            return AliceEventFlags.None;

        float dt = input.deltaTime > 0f ? input.deltaTime : 0f;
        TickCooldowns(dt);

        // Health.png evaluates "Health <= threshold AND in First Stage" BEFORE "Health <= 0".
        if (Stage == AliceStage.Stage1 &&
            input.maxHealth > 0f &&
            input.currentHealth <= input.maxHealth * _config.stage2HealthRatio)
        {
            Stage = AliceStage.Stage2;
            Phase = AlicePhase.StageTransition;
            SubPhase = AliceAttackSubPhase.None;
            _subPhaseTimer = 0f;
            _slamWindowDamageTaken = 0f;
            return AliceEventFlags.StartedStage2Transition;
        }

        if (Stage == AliceStage.Stage2 &&
            Phase != AlicePhase.StageTransition &&
            input.currentHealth <= 0f)
        {
            Phase = AlicePhase.Dead;
            SubPhase = AliceAttackSubPhase.None;
            return AliceEventFlags.Died;
        }

        switch (Phase)
        {
            case AlicePhase.Idle:
                return TickIdle(input);
            case AlicePhase.InitialAnimation:
                return TickInitialAnimation(dt);
            case AlicePhase.StageTransition:
                return TickStageTransition(dt);
            case AlicePhase.Summoning:
                return TickSummoning(dt);
            case AlicePhase.Seeking:
                return TickSeeking(dt, input);
            case AlicePhase.ScytheAttack:
                return TickScytheAttack(dt);
            case AlicePhase.TeaGunAttack:
                return TickTeaGunAttack(dt, input);
            case AlicePhase.SlammingAttack:
                return TickSlammingAttack(dt);
            case AlicePhase.Teleporting:
                return TickTeleporting(dt, input.teleportArrived);
            default:
                return AliceEventFlags.None;
        }
    }

    /// <summary>
    /// Chooses Act 1 minion spawns within budget and alive-cap while excluding mini-bosses.
    /// </summary>
    public static List<AliceSummonSpec> SelectSummons(
        IReadOnlyList<AliceSummonSpec> pool,
        AliceStage stage,
        int budget,
        int aliveCount,
        int maxAlive,
        Func<int, int> nextIndex)
    {
        var chosen = new List<AliceSummonSpec>();
        if (pool == null || pool.Count == 0 || budget <= 0)
            return chosen;

        int slotsRemaining = Math.Max(0, maxAlive - aliveCount);
        if (slotsRemaining == 0)
            return chosen;

        var eligible = new List<AliceSummonSpec>(pool.Count);
        int stageNum = (int)stage;
        for (int i = 0; i < pool.Count; i++)
        {
            var entry = pool[i];
            if (IsDisallowedSummon(entry)) continue;
            if (entry.minStage > stageNum) continue;
            if (entry.cost <= budget)
                eligible.Add(entry);
        }

        int remainingBudget = budget;
        while (eligible.Count > 0 && chosen.Count < slotsRemaining)
        {
            int idx = nextIndex != null ? nextIndex(eligible.Count) : 0;
            if (idx < 0 || idx >= eligible.Count) idx = 0;

            var pick = eligible[idx];
            chosen.Add(pick);
            remainingBudget -= pick.cost;

            for (int i = eligible.Count - 1; i >= 0; i--)
            {
                if (eligible[i].cost > remainingBudget)
                    eligible.RemoveAt(i);
            }
        }

        return chosen;
    }

    private static bool IsDisallowedSummon(AliceSummonSpec entry)
    {
        if (entry.isMiniBoss || entry.cost <= 0) return true;
        if (string.IsNullOrEmpty(entry.id)) return false;

        string id = entry.id.ToLowerInvariant();
        return id.Contains("caterpillar") ||
               id.Contains("deck") ||
               id.Contains("cheshire") ||
               id.Contains("heavy") ||
               id.Contains("alice") ||
               id.Contains("boss");
    }

    private void TickCooldowns(float dt)
    {
        if (_scytheCooldownRemaining > 0f) _scytheCooldownRemaining = Math.Max(0f, _scytheCooldownRemaining - dt);
        if (_teaGunCooldownRemaining > 0f) _teaGunCooldownRemaining = Math.Max(0f, _teaGunCooldownRemaining - dt);
        if (_slamCooldownRemaining > 0f) _slamCooldownRemaining = Math.Max(0f, _slamCooldownRemaining - dt);
    }

    private AliceEventFlags TickIdle(in AliceTickInput input)
    {
        if (!input.playerInSight)
            return AliceEventFlags.None;

        Phase = AlicePhase.InitialAnimation;
        SubPhase = AliceAttackSubPhase.None;
        _subPhaseTimer = 0f;
        return AliceEventFlags.EnteredInitialAnimation;
    }

    private AliceEventFlags TickInitialAnimation(float dt)
    {
        _subPhaseTimer += dt;
        if (_subPhaseTimer < _config.initialAnimationDuration)
            return AliceEventFlags.None;

        _forceNextSummon = true;
        return EnterSummoning();
    }

    private AliceEventFlags TickStageTransition(float dt)
    {
        _subPhaseTimer += dt;
        if (_subPhaseTimer < _config.stageTransitionDuration)
            return AliceEventFlags.None;

        _forceNextSummon = true;
        return AliceEventFlags.CompletedStage2Transition | EnterSummoning();
    }

    private AliceEventFlags EnterSummoning()
    {
        Phase = AlicePhase.Summoning;
        float interval = Stage == AliceStage.Stage1 ? _config.stage1SummonInterval : _config.stage2SummonInterval;

        if (_forceNextSummon || _summonTimer >= interval)
        {
            _forceNextSummon = false;
            _summonTimer = 0f;
            SubPhase = AliceAttackSubPhase.Active;
            _subPhaseTimer = 0f;
            return AliceEventFlags.ExecutedSummon;
        }

        SubPhase = AliceAttackSubPhase.WaitingForTimer;
        _subPhaseTimer = 0f;
        _summonWaitCount = 0;
        return AliceEventFlags.StartedSummonWait;
    }

    private AliceEventFlags TickSummoning(float dt)
    {
        if (SubPhase == AliceAttackSubPhase.Active)
        {
            _subPhaseTimer += dt;
            if (_subPhaseTimer >= _config.summonAnimDuration)
                EnterSeeking();
            return AliceEventFlags.None;
        }

        // WaitingForTimer branch: checks wait <= summonMaxWaits (wait > 2 returns to Seeking).
        _summonTimer += dt;
        _subPhaseTimer += dt;

        float interval = Stage == AliceStage.Stage1 ? _config.stage1SummonInterval : _config.stage2SummonInterval;
        if (_forceNextSummon || _summonTimer >= interval)
        {
            _forceNextSummon = false;
            _summonTimer = 0f;
            SubPhase = AliceAttackSubPhase.Active;
            _subPhaseTimer = 0f;
            return AliceEventFlags.ExecutedSummon;
        }

        if (_subPhaseTimer >= _config.summonWaitTickDuration)
        {
            _subPhaseTimer = 0f;
            _summonWaitCount++;
            if (_summonWaitCount > _config.summonMaxWaits)
                EnterSeeking();
        }

        return AliceEventFlags.None;
    }

    private void EnterSeeking()
    {
        Phase = AlicePhase.Seeking;
        SubPhase = AliceAttackSubPhase.None;
        _subPhaseTimer = 0f;
    }

    private AliceEventFlags TickSeeking(float dt, in AliceTickInput input)
    {
        _summonTimer += dt;
        float summonInterval = Stage == AliceStage.Stage1 ? _config.stage1SummonInterval : _config.stage2SummonInterval;

        if (_summonTimer >= summonInterval)
        {
            if (Stage == AliceStage.Stage1 || input.random01 <= _config.stage2SummonChance)
                return EnterSummoning();

            // Stage 2 chance failed: delay next check cleanly rather than rolling every frame.
            _summonTimer = summonInterval * 0.5f;
        }

        if (!input.hasLineOfSight)
            return AliceEventFlags.None;

        if (input.distanceToPlayer <= _config.scytheRange && _scytheCooldownRemaining <= 0f)
            return BeginScythe();

        if (Stage == AliceStage.Stage1)
        {
            if (input.distanceToPlayer > _config.scytheRange && input.distanceToPlayer <= _config.teaGunReach && _teaGunCooldownRemaining <= 0f)
            {
                Phase = AlicePhase.TeaGunAttack;
                SubPhase = AliceAttackSubPhase.Anticipation;
                _subPhaseTimer = 0f;
                return AliceEventFlags.StartedTeaGunAnticipation;
            }
        }
        else
        {
            if (input.distanceToPlayer <= _config.slamTriggerRange && _slamCooldownRemaining <= 0f)
            {
                Phase = AlicePhase.SlammingAttack;
                SubPhase = AliceAttackSubPhase.Anticipation;
                _subPhaseTimer = 0f;
                _slamWindowDamageTaken = 0f;
                return AliceEventFlags.StartedSlamCharge;
            }
        }

        return AliceEventFlags.None;
    }

    private AliceEventFlags TickScytheAttack(float dt)
    {
        _subPhaseTimer += dt;
        switch (SubPhase)
        {
            case AliceAttackSubPhase.Anticipation:
                if (_subPhaseTimer >= _config.scytheAnticipation)
                {
                    SubPhase = AliceAttackSubPhase.Active;
                    _subPhaseTimer = 0f;
                    return AliceEventFlags.ExecutedScytheSwing;
                }
                break;

            case AliceAttackSubPhase.Active:
                if (_subPhaseTimer >= _config.scytheSwingDuration)
                {
                    SubPhase = AliceAttackSubPhase.Recovery;
                    _subPhaseTimer = 0f;
                    _scytheCooldownRemaining = _config.scytheCooldown;
                }
                break;

            case AliceAttackSubPhase.Recovery:
                if (_subPhaseTimer >= _config.scytheRecovery)
                    EnterSeeking();
                break;
        }

        return AliceEventFlags.None;
    }

    private AliceEventFlags BeginScythe()
    {
        Phase = AlicePhase.ScytheAttack;
        SubPhase = AliceAttackSubPhase.Anticipation;
        _subPhaseTimer = 0f;
        return AliceEventFlags.StartedScytheAnticipation;
    }

    private AliceEventFlags TickTeaGunAttack(float dt, in AliceTickInput input)
    {
        // A close target interrupts the beam, never the scythe warning.
        if (input.hasLineOfSight && input.distanceToPlayer <= _config.scytheRange && _scytheCooldownRemaining <= 0f)
        {
            if (SubPhase == AliceAttackSubPhase.Active)
                _teaGunCooldownRemaining = _config.teaGunRecharge;
            return BeginScythe();
        }
        _subPhaseTimer += dt;
        switch (SubPhase)
        {
            case AliceAttackSubPhase.Anticipation:
                if (_subPhaseTimer >= _config.teaGunAnticipation)
                {
                    SubPhase = AliceAttackSubPhase.Active;
                    _subPhaseTimer = 0f;
                    _teaGunTickTimer = 0f;
                    return AliceEventFlags.StartedTeaGunBeam | AliceEventFlags.TeaGunTickDamage;
                }
                break;

            case AliceAttackSubPhase.Active:
                if (_subPhaseTimer >= _config.teaGunDuration)
                {
                    SubPhase = AliceAttackSubPhase.Recovery;
                    _subPhaseTimer = 0f;
                    _teaGunCooldownRemaining = _config.teaGunRecharge;
                    return AliceEventFlags.None;
                }

                _teaGunTickTimer += dt;
                if (_teaGunTickTimer >= _config.teaGunTickInterval)
                {
                    _teaGunTickTimer -= _config.teaGunTickInterval;
                    return AliceEventFlags.TeaGunTickDamage;
                }
                break;

            case AliceAttackSubPhase.Recovery:
                if (_subPhaseTimer >= _config.teaGunRecovery)
                    EnterSeeking();
                break;
        }

        return AliceEventFlags.None;
    }

    private AliceEventFlags TickSlammingAttack(float dt)
    {
        _subPhaseTimer += dt;
        switch (SubPhase)
        {
            case AliceAttackSubPhase.Anticipation:
                if (_subPhaseTimer >= _config.slamAnticipation)
                {
                    SubPhase = AliceAttackSubPhase.Recovery;
                    _subPhaseTimer = 0f;
                    _slamCooldownRemaining = _config.slamCooldown;
                    return AliceEventFlags.ExecutedSlamImpact;
                }
                break;

            case AliceAttackSubPhase.Recovery:
                if (_subPhaseTimer >= _config.slamRecovery)
                {
                    if (_slamWindowDamageTaken >= _config.panicTeleportDamageThreshold)
                    {
                        _slamWindowDamageTaken = 0f;
                        Phase = AlicePhase.Teleporting;
                        SubPhase = AliceAttackSubPhase.BurrowDigging;
                        _subPhaseTimer = 0f;
                        return AliceEventFlags.StartedTeleportDig;
                    }

                    _slamWindowDamageTaken = 0f;
                    EnterSeeking();
                }
                break;
        }

        return AliceEventFlags.None;
    }

    private AliceEventFlags TickTeleporting(float dt, bool arrived)
    {
        _subPhaseTimer += dt;
        switch (SubPhase)
        {
            case AliceAttackSubPhase.BurrowDigging:
                if (_subPhaseTimer >= _config.digDuration)
                {
                    SubPhase = AliceAttackSubPhase.BurrowMoving;
                    _subPhaseTimer = 0f;
                    return AliceEventFlags.StartedTeleportMove;
                }
                break;

            case AliceAttackSubPhase.BurrowMoving:
                if (arrived || _subPhaseTimer >= _config.maxBurrowTravelDuration)
                {
                    SubPhase = AliceAttackSubPhase.BurrowEmerging;
                    _subPhaseTimer = 0f;
                    return AliceEventFlags.StartedTeleportEmerge;
                }
                break;

            case AliceAttackSubPhase.BurrowEmerging:
                if (_subPhaseTimer >= _config.emergeDuration)
                {
                    _forceNextSummon = true;
                    return EnterSummoning();
                }
                break;
        }

        return AliceEventFlags.None;
    }

    private float ComputeSubPhaseNormalized()
    {
        float duration = 0f;
        switch (Phase)
        {
            case AlicePhase.InitialAnimation: duration = _config.initialAnimationDuration; break;
            case AlicePhase.StageTransition: duration = _config.stageTransitionDuration; break;
            case AlicePhase.ScytheAttack:
                duration = SubPhase == AliceAttackSubPhase.Anticipation ? _config.scytheAnticipation
                    : SubPhase == AliceAttackSubPhase.Active ? _config.scytheSwingDuration
                    : _config.scytheRecovery;
                break;
            case AlicePhase.TeaGunAttack:
                duration = SubPhase == AliceAttackSubPhase.Anticipation ? _config.teaGunAnticipation
                    : SubPhase == AliceAttackSubPhase.Active ? _config.teaGunDuration
                    : _config.teaGunRecovery;
                break;
            case AlicePhase.SlammingAttack:
                duration = SubPhase == AliceAttackSubPhase.Anticipation ? _config.slamAnticipation
                    : _config.slamRecovery;
                break;
            case AlicePhase.Teleporting:
                duration = SubPhase == AliceAttackSubPhase.BurrowDigging ? _config.digDuration
                    : SubPhase == AliceAttackSubPhase.BurrowMoving ? _config.maxBurrowTravelDuration
                    : _config.emergeDuration;
                break;
        }

        if (duration <= 0f) return 0f;
        float t = _subPhaseTimer / duration;
        return t < 0f ? 0f : (t > 1f ? 1f : t);
    }
}
