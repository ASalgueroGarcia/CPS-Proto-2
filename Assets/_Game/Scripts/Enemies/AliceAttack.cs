using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Runtime attack strategy for the two-stage Alice in Wonderland boss.
/// Bridges <see cref="AliceStateMachine"/> with <see cref="Enemy"/>, <see cref="Health"/>,
/// <see cref="NavMeshAgent"/>, <see cref="IEnemySpawner"/>, and <see cref="AliceVisualTelegraphs"/>.
/// </summary>
public sealed partial class AliceAttack : MonoBehaviour,
    IEnemyAttackStrategy,
    IEnemyAttackStateExitHandler,
    IEnemySpawner,
    IEnemySoundProfile
{
    [Header("Configuration")]
    [SerializeField] private AliceSettings settings;

    [Header("Optional Scene/Visual References")]
    [SerializeField] private AliceVisualTelegraphs visualTelegraphs;
    [SerializeField] private NavMeshAgent navAgent;

    private readonly List<Health> aliveSummons = new List<Health>();
    private readonly List<AliceSummonSpec> cachedPoolSpecs = new List<AliceSummonSpec>();
    private readonly Collider[] overlapBuffer = new Collider[32];
    private readonly RaycastHit[] raycastBuffer = new RaycastHit[16];

    private AliceStateMachine stateMachine;
    private Health health;
    private Enemy enemyOwner;
    private Collider[] ownColliders;

    private bool initialized;
    private bool createdRuntimeSettings;
    private bool isDead;
    private bool hasSlamImpactSoundPlayed;
    private float nextBodySlamTime;
    private float teaGunAimYaw;
    private Vector3 scytheAimForward = Vector3.forward;
    private Vector3 teleportDestination;
    private Vector3 lastPlayerPosition;
    private Vector3 playerVelocity;
    private bool sampledPlayer;
    private bool scytheConnected;

    public AliceStateMachine StateMachine => stateMachine;
    public AliceSettings Settings => settings;

    public int AliveSummonCount
    {
        get
        {
            PruneDeadSummons();
            return aliveSummons.Count;
        }
    }

    public event Action<GameObject> OnEnemySpawned;

    public EnemySounds Sounds => new EnemySounds(SoundId.AliceHurt, SoundId.AliceDeath, chase: SoundId.AliceRun);

    public float ApproachDuration => 0.05f;
    public float ExecutingDuration => 1000000f;
    public bool IsExecutionComplete => false;
    public bool BeginsWindupAtAnyDistance => true;

    public void Configure(AliceSettings customSettings)
    {
        if (createdRuntimeSettings && settings != null && settings != customSettings)
        {
            if (Application.isPlaying) Destroy(settings);
            else DestroyImmediate(settings);
            createdRuntimeSettings = false;
        }
        settings = customSettings;
        initialized = false;
        Initialize();
    }

    private void OnDestroy()
    {
        SubscribeHealth(false);
        if (createdRuntimeSettings && settings != null)
        {
            if (Application.isPlaying) Destroy(settings);
            else DestroyImmediate(settings);
            settings = null;
            createdRuntimeSettings = false;
        }
    }

    private void Awake()
    {
        Initialize();
    }

    private void OnEnable()
    {
        SubscribeHealth(true);
    }

    private void OnDisable()
    {
        SubscribeHealth(false);
        Sfx.Loop(this, SoundId.AliceRun, false);
        if (visualTelegraphs != null) visualTelegraphs.HideAllCombatTelegraphs();
    }

    public void Initialize()
    {
        if (initialized) return;
        initialized = true;
        sampledPlayer = false;

        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<AliceSettings>();
            createdRuntimeSettings = true;
        }
        if (visualTelegraphs == null) visualTelegraphs = GetComponent<AliceVisualTelegraphs>();
        if (navAgent == null) navAgent = GetComponent<NavMeshAgent>();
        if (health == null) health = GetComponent<Health>();
        if (enemyOwner == null) enemyOwner = GetComponent<Enemy>();
        ownColliders = GetComponentsInChildren<Collider>(true);

        stateMachine = new AliceStateMachine(settings.ToStateMachineConfig());

        if (navAgent != null)
        {
            navAgent.stoppingDistance = settings.stoppingDistance;
            navAgent.angularSpeed = settings.rotationSpeedDegPerSec;
        }

        // Enemy.Awake may run after this strategy. Both must use the same base HP.
        if (enemyOwner != null) enemyOwner.Settings.maxHealth = settings.maxHealth;
        float expectedMaxHp = settings.maxHealth * EnemyHealthModifier.m;
        if (health != null && Mathf.Abs(health.maxHealth - expectedMaxHp) > 0.01f)
        {
            health.SetMaxHealth(expectedMaxHp);
            health.ResetHealth();
        }

        if (visualTelegraphs != null) visualTelegraphs.EnsureInitialized();

        RebuildPoolCache();
        SubscribeHealth(true);
    }

    public void OnApproachTarget(Enemy owner, float distanceToPlayer)
    {
        if (owner != null && owner.PlayerTransform != null)
            FaceDirection(owner.PlayerTransform.position - transform.position, 1f);
    }

    public void OnWindup(Enemy owner)
    {
        if (owner != null && owner.PlayerTransform != null)
            FaceDirection(owner.PlayerTransform.position - transform.position, 1f);
    }

    public void OnExecute(Enemy owner, float distanceToPlayer)
    {
        if (owner == null || owner.PlayerTransform == null) return;
        Step(owner.PlayerTransform.position, Time.deltaTime, owner.PlayerHealth, owner);
    }

    public void OnCooldown(Enemy owner, float distanceToPlayer) { }

    public void OnAttackStateExit(Enemy owner, EnemyAttackStateMachine.State state)
    {
        if (visualTelegraphs != null) visualTelegraphs.HideAllCombatTelegraphs();
        Sfx.Loop(this, SoundId.AliceRun, false);
    }

    /// <summary>
    /// Advances Alice by one frame against a target player position and Health.
    /// Safe for both <see cref="Enemy"/> execution and direct PlayMode tests.
    /// </summary>
    public void Step(Vector3 playerPosition, float deltaTime, Health playerHealth = null, Enemy owner = null)
    {
        if (!initialized) Initialize();
        if (isDead || stateMachine == null || stateMachine.Phase == AlicePhase.Dead) return;

        if (owner != null) enemyOwner = owner;
        playerVelocity = sampledPlayer && deltaTime > 0f
            ? Vector3.ProjectOnPlane(playerPosition - lastPlayerPosition, Vector3.up) / deltaTime
            : Vector3.zero;
        sampledPlayer = true;
        lastPlayerPosition = playerPosition;

        float currentHp = health != null ? health.currentHealth : settings.maxHealth;
        float maxHp = health != null ? health.maxHealth : settings.maxHealth;

        Vector3 flatDelta = playerPosition - transform.position;
        flatDelta.y = 0f;
        float flatDist = flatDelta.magnitude;

        bool inSight = flatDist <= settings.detectionRange;
        bool needsSight = stateMachine.Phase == AlicePhase.Seeking ||
            (stateMachine.Phase == AlicePhase.TeaGunAttack && flatDist <= settings.scytheRange);
        bool hasLos = needsSight && HasLineOfSightTo(playerPosition);

        bool arrivedTeleport = false;
        if (stateMachine.Phase == AlicePhase.Teleporting && stateMachine.SubPhase == AliceAttackSubPhase.BurrowMoving)
        {
            Vector3 toDest = teleportDestination - transform.position;
            toDest.y = 0f;
            arrivedTeleport = toDest.magnitude <= 0.65f;
        }

        AliceEventFlags events = stateMachine.Tick(new AliceTickInput
        {
            deltaTime = deltaTime,
            distanceToPlayer = flatDist,
            currentHealth = currentHp,
            maxHealth = maxHp,
            hasLineOfSight = hasLos,
            playerInSight = inSight,
            teleportArrived = arrivedTeleport,
            random01 = UnityEngine.Random.value
        });

        HandleEvents(events, playerPosition, playerHealth);
        UpdatePhaseBehavior(playerPosition, deltaTime, playerHealth);
    }

    private void HandleEvents(AliceEventFlags events, Vector3 playerPosition, Health playerHealth)
    {
        if (events == AliceEventFlags.None) return;

        if ((events & AliceEventFlags.EnteredInitialAnimation) != 0)
        {
            TriggerAnimator("alert");
        }

        if ((events & AliceEventFlags.StartedStage2Transition) != 0)
        {
            if (health != null) health.SetStateInvulnerability(true);
            if (visualTelegraphs != null) visualTelegraphs.HideAllCombatTelegraphs();
            Sfx.Play(SoundId.AliceScream);
            TriggerAnimator("alert");
        }

        if ((events & AliceEventFlags.CompletedStage2Transition) != 0)
        {
            if (health != null) health.SetStateInvulnerability(false);
            if (visualTelegraphs != null) visualTelegraphs.SetStage2ActiveImmediate(settings.stage2ScaleMultiplier);
        }

        if ((events & AliceEventFlags.StartedScytheAnticipation) != 0)
        {
            Vector3 dir = FlatDirection(transform.position, playerPosition);
            if (dir.sqrMagnitude > 0.001f) scytheAimForward = dir;
            TriggerAnimator("windup");
        }

        if ((events & AliceEventFlags.ExecutedScytheSwing) != 0)
        {
            Sfx.Play(SoundId.AliceAttack);
            TriggerAnimator("attack");
            scytheConnected = false;
        }

        if ((events & AliceEventFlags.StartedTeaGunAnticipation) != 0)
        {
            Vector3 dir = FlatDirection(transform.position, playerPosition);
            teaGunAimYaw = dir.sqrMagnitude > 0.001f
                ? Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg
                : transform.eulerAngles.y;
            TriggerAnimator("windup");
        }

        if ((events & AliceEventFlags.StartedTeaGunBeam) != 0)
        {
            TriggerAnimator("attack");
        }

        if ((events & AliceEventFlags.TeaGunTickDamage) != 0)
        {
            Sfx.Play(SoundId.AliceTeaGun);
            TryApplyTeaGunDamage(playerPosition, playerHealth);
        }

        if ((events & AliceEventFlags.StartedSlamCharge) != 0)
        {
            hasSlamImpactSoundPlayed = false;
            TriggerAnimator("windup");
        }

        if ((events & AliceEventFlags.ExecutedSlamImpact) != 0)
        {
            PerformSlamImpact(playerPosition, playerHealth);
        }

        if ((events & AliceEventFlags.StartedTeleportDig) != 0)
        {
            Sfx.Play(SoundId.AliceFloorboards);
            if (visualTelegraphs != null) visualTelegraphs.HideAllCombatTelegraphs();
        }

        if ((events & AliceEventFlags.StartedTeleportMove) != 0)
        {
            if (health != null) health.SetStateInvulnerability(true);
            teleportDestination = FindBestTeleportDestination(playerPosition);
            if (navAgent != null)
            {
                navAgent.stoppingDistance = 0f;
                navAgent.autoBraking = false;
            }
            SetAgentDestination(teleportDestination, settings.teleportMoveSpeed);
            Sfx.Play(SoundId.AliceFloorboards);
        }

        if ((events & AliceEventFlags.StartedTeleportEmerge) != 0)
        {
            if (health != null) health.SetStateInvulnerability(false);
            if (navAgent != null)
            {
                navAgent.stoppingDistance = settings.stoppingDistance;
                navAgent.autoBraking = true;
            }
            StopAgent();
            Sfx.Play(SoundId.AliceFloorboards);
        }

        if ((events & AliceEventFlags.ExecutedSummon) != 0)
        {
            Sfx.Play(SoundId.AliceSummon);
            TriggerAnimator("attack");
            ExecuteSummonWave();
        }

        if ((events & AliceEventFlags.Died) != 0)
        {
            HandleDeath();
        }
    }

    private void UpdatePhaseBehavior(Vector3 playerPosition, float deltaTime, Health playerHealth)
    {
        AlicePhase phase = stateMachine.Phase;
        float moveSpeed = stateMachine.Stage == AliceStage.Stage1 ? settings.stage1MoveSpeed : settings.stage2MoveSpeed;
        bool isMovingLoop = false;

        if (visualTelegraphs != null && phase != AlicePhase.Teleporting)
            visualTelegraphs.ApplyBurrowVisual(AliceAttackSubPhase.None, 0f);

        if (phase != AlicePhase.Teleporting && phase != AlicePhase.StageTransition)
        {
            Vector3 away = Vector3.ProjectOnPlane(transform.position - playerPosition, Vector3.up);
            float gap = settings.stoppingDistance - away.magnitude;
            if (gap > 0f)
                MoveStepSafe((away.sqrMagnitude > 0.0001f ? away.normalized : -transform.forward) * gap);
        }

        switch (phase)
        {
            case AlicePhase.Seeking:
                HideAttackSpecificTelegraphs();
                Vector3 toPlayer = playerPosition - transform.position;
                toPlayer.y = 0f;
                if (toPlayer.magnitude > settings.stoppingDistance)
                {
                    MoveToward(playerPosition, moveSpeed, deltaTime);
                    isMovingLoop = true;
                }
                else
                {
                    StopAgent();
                    FaceDirection(toPlayer, deltaTime);
                }
                bool isMovingBody = isMovingLoop || (navAgent != null && navAgent.velocity.sqrMagnitude > 0.25f);
                TryBodySlamContact(playerPosition, playerHealth, isMovingBody);
                break;

            case AlicePhase.ScytheAttack:
                if (visualTelegraphs != null) visualTelegraphs.HideTeaGunBeam();
                UpdateScytheBehavior(playerPosition, deltaTime);
                if (!scytheConnected && stateMachine.SubPhase == AliceAttackSubPhase.Active)
                    PerformScytheHitCheck(playerPosition, playerHealth);
                break;

            case AlicePhase.TeaGunAttack:
                StopAgent();
                UpdateTeaGunBehavior(playerPosition, deltaTime);
                break;

            case AlicePhase.SlammingAttack:
                Vector3 beforeCharge = transform.position;
                UpdateSlamBehavior(playerPosition, deltaTime);
                // Do not consume the impact with contact invulnerability during the final approach.
                if (stateMachine.SubPhase == AliceAttackSubPhase.Anticipation &&
                    (1f - stateMachine.SubPhaseNormalized) * settings.slamAnticipation > settings.bodySlamHitCooldown)
                {
                    isMovingLoop = (transform.position - beforeCharge).sqrMagnitude > 0.0001f;
                    TryBodySlamContact(playerPosition, playerHealth, isMovingLoop);
                }
                break;

            case AlicePhase.StageTransition:
                StopAgent();
                FaceDirection(playerPosition - transform.position, deltaTime);
                if (visualTelegraphs != null)
                    visualTelegraphs.ApplyStageTransitionVisual(stateMachine.SubPhaseNormalized, settings.stage2ScaleMultiplier);
                break;

            case AlicePhase.Teleporting:
                UpdateTeleportBehavior(deltaTime);
                break;

            default:
                StopAgent();
                HideAttackSpecificTelegraphs();
                if (phase == AlicePhase.Summoning || phase == AlicePhase.InitialAnimation)
                    FaceDirection(playerPosition - transform.position, deltaTime);
                break;
        }

        if (visualTelegraphs != null)
        {
            visualTelegraphs.Pose(phase, stateMachine.SubPhase, stateMachine.SubPhaseNormalized, isMovingLoop);
            bool showBodySlam = isMovingLoop && settings.bodySlamDamage > 0f;
            visualTelegraphs.ShowBodySlamRing(showBodySlam, settings.bodySlamRadius);
        }

        Sfx.Loop(this, SoundId.AliceRun, isMovingLoop);
    }

    private void UpdateScytheBehavior(Vector3 playerPosition, float deltaTime)
    {
        AliceAttackSubPhase sub = stateMachine.SubPhase;
        if (sub == AliceAttackSubPhase.Anticipation)
        {
            StopAgent();
            Vector3 desired = FlatDirection(transform.position, playerPosition);
            // Close the gap during the windup, then commit to the displayed direction.
            ApproachForStrike(playerPosition, desired, settings.scytheLungeSpeed * deltaTime);
            if (desired.sqrMagnitude > 0.001f) scytheAimForward = Vector3.Slerp(scytheAimForward, desired, deltaTime * 8f).normalized;
            FaceDirection(scytheAimForward, deltaTime, 12f);

            if (visualTelegraphs != null)
                visualTelegraphs.ShowScytheTelegraph(scytheAimForward, settings.scytheRange, settings.scytheArcDegrees, stateMachine.SubPhaseNormalized, false);
        }
        else if (sub == AliceAttackSubPhase.Active)
        {
            if (settings.scytheLungeSpeed > 0f)
                ApproachForStrike(playerPosition, scytheAimForward, settings.scytheLungeSpeed * deltaTime);
            FaceDirection(scytheAimForward, deltaTime, 18f);
            if (visualTelegraphs != null)
                visualTelegraphs.ShowScytheTelegraph(scytheAimForward, settings.scytheRange, settings.scytheArcDegrees, 1f, true);
        }
        else
        {
            StopAgent();
            if (visualTelegraphs != null) visualTelegraphs.HideScytheTelegraph();
        }
    }

    private void UpdateTeaGunBehavior(Vector3 playerPosition, float deltaTime)
    {
        Vector3 toPlayer = FlatDirection(transform.position, playerPosition);
        if (toPlayer.sqrMagnitude > 0.001f)
        {
            float targetYaw = Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg;
            float maxDeg = stateMachine.SubPhase == AliceAttackSubPhase.Anticipation
                ? settings.rotationSpeedDegPerSec * deltaTime
                : settings.teaGunRotationDegPerSec * deltaTime;
            teaGunAimYaw = Mathf.MoveTowardsAngle(teaGunAimYaw, targetYaw, maxDeg);
        }

        Vector3 aimDir = Quaternion.Euler(0f, teaGunAimYaw, 0f) * Vector3.forward;
        transform.rotation = Quaternion.Euler(0f, teaGunAimYaw, 0f);

        if (stateMachine.SubPhase == AliceAttackSubPhase.Anticipation || stateMachine.SubPhase == AliceAttackSubPhase.Active)
        {
            ComputeTeaGunSegment(aimDir, out Vector3 origin, out Vector3 endPoint, out _);
            if (visualTelegraphs != null)
                visualTelegraphs.ShowTeaGunBeam(origin, endPoint, stateMachine.SubPhase == AliceAttackSubPhase.Anticipation);
        }
        else
        {
            if (visualTelegraphs != null) visualTelegraphs.HideTeaGunBeam();
        }
    }

    private void ApproachForStrike(Vector3 player, Vector3 direction, float step)
    {
        float gap = Vector3.ProjectOnPlane(player - transform.position, Vector3.up).magnitude;
        MoveStepSafe(direction * Mathf.Min(step, Mathf.Max(0f, gap - settings.stoppingDistance)));
    }

    private void UpdateSlamBehavior(Vector3 playerPosition, float deltaTime)
    {
        if (stateMachine.SubPhase == AliceAttackSubPhase.Anticipation)
        {
            // Lead only within the remaining charge time. The ring follows the actual impact center.
            float remaining = settings.slamAnticipation * (1f - stateMachine.SubPhaseNormalized);
            Vector3 lead = Vector3.ClampMagnitude(playerVelocity * Mathf.Min(settings.slamLeadTime, remaining),
                settings.slamChargeSpeed * remaining);
            Vector3 intercept = Vector3.ProjectOnPlane(playerPosition + lead - transform.position, Vector3.up);
            // A committed charge uses the same NavMesh-clipped step as a lunge. Agent path
            // acceleration otherwise keeps Alice travelling past an opponent crossing her path.
            StopAgent();
            ApproachForStrike(playerPosition, intercept.normalized,
                Mathf.Min(intercept.magnitude, settings.slamChargeSpeed * deltaTime));
            FaceDirection(playerPosition - transform.position, deltaTime, 10f);
            if (visualTelegraphs != null)
                visualTelegraphs.ShowSlamTelegraph(transform.position, settings.slamAoERadius, stateMachine.SubPhaseNormalized);
        }
        else
        {
            StopAgent();
            if (visualTelegraphs != null) visualTelegraphs.HideSlamTelegraph();
        }
    }

    private void UpdateTeleportBehavior(float deltaTime)
    {
        AliceAttackSubPhase sub = stateMachine.SubPhase;
        if (sub == AliceAttackSubPhase.BurrowMoving)
        {
            MoveToward(teleportDestination, settings.teleportMoveSpeed, deltaTime);
        }
        else
        {
            StopAgent();
        }

        if (visualTelegraphs != null)
            visualTelegraphs.ApplyBurrowVisual(sub, stateMachine.SubPhaseNormalized);
    }

    private void HideAttackSpecificTelegraphs()
    {
        if (visualTelegraphs == null) return;
        visualTelegraphs.HideScytheTelegraph();
        visualTelegraphs.HideTeaGunBeam();
        visualTelegraphs.HideSlamTelegraph();
    }

    private void PerformScytheHitCheck(Vector3 playerPosition, Health playerHealth)
    {
        if (playerHealth == null) return;
        Vector3 flatToPlayer = playerPosition - transform.position;
        flatToPlayer.y = 0f;
        float dist = flatToPlayer.magnitude;
        if (dist > settings.scytheRange) return;

        float cosThreshold = Mathf.Cos(settings.scytheArcDegrees * 0.5f * Mathf.Deg2Rad);
        float dot = dist > 0.001f ? Vector3.Dot(scytheAimForward, flatToPlayer / dist) : 1f;
        if (dot >= cosThreshold)
        {
            scytheConnected = true;
            playerHealth.TakeDamage(settings.scytheDamage * EnemyDamageModifier.m, transform.position, 5f);
        }
    }

    private void TryApplyTeaGunDamage(Vector3 playerPosition, Health playerHealth)
    {
        if (playerHealth == null) return;
        Vector3 aimDir = Quaternion.Euler(0f, teaGunAimYaw, 0f) * Vector3.forward;
        ComputeTeaGunSegment(aimDir, out Vector3 origin, out Vector3 endPoint, out _);

        Vector2 a = new Vector2(origin.x, origin.z);
        Vector2 b = new Vector2(endPoint.x, endPoint.z);
        Vector2 p = new Vector2(playerPosition.x, playerPosition.z);

        Vector2 ab = b - a;
        float lenSq = ab.sqrMagnitude;
        if (lenSq < 0.0001f) return;

        float proj = Vector2.Dot(p - a, ab) / lenSq;
        // A clipped endpoint must not leak the beam radius through a thin wall.
        if (proj < 0f || proj > 1f) return;
        Vector2 closest = a + ab * proj;
        float hitRadius = settings.teaGunBeamRadius + 0.45f;
        if ((p - closest).sqrMagnitude <= hitRadius * hitRadius)
        {
            playerHealth.TakeDamage(settings.teaGunDamage * EnemyDamageModifier.m, origin, 2.5f);
        }
    }

    private void ComputeTeaGunSegment(Vector3 aimDir, out Vector3 origin, out Vector3 endPoint, out float distance)
    {
        origin = visualTelegraphs != null
            ? visualTelegraphs.GetMuzzleWorldPosition()
            : transform.position + Vector3.up * 1.1f;

        Vector3 flatAim = new Vector3(aimDir.x, 0f, aimDir.z);
        if (flatAim.sqrMagnitude < 0.0001f) flatAim = transform.forward;
        flatAim.Normalize();

        distance = settings.teaGunReach;
        int hitCount = Physics.RaycastNonAlloc(origin, flatAim, raycastBuffer, settings.teaGunReach, ~0, QueryTriggerInteraction.Ignore);
        float closestWall = settings.teaGunReach;
        for (int i = 0; i < hitCount; i++)
        {
            Collider c = raycastBuffer[i].collider;
            if (c == null || IsOwnCollider(c)) continue;
            if (c.GetComponentInParent<Player>() != null) continue;
            if (c.GetComponentInParent<Enemy>() != null) continue;

            if (raycastBuffer[i].distance < closestWall)
                closestWall = raycastBuffer[i].distance;
        }

        distance = closestWall;
        endPoint = origin + flatAim * distance;
    }

    private void PerformSlamImpact(Vector3 playerPosition, Health playerHealth)
    {
        if (!hasSlamImpactSoundPlayed)
        {
            hasSlamImpactSoundPlayed = true;
            Sfx.Play(SoundId.AliceAttack);
        }

        if (visualTelegraphs != null)
            visualTelegraphs.TriggerSlamShockwave(transform.position, settings.slamAoERadius);

        if (playerHealth != null)
        {
            Vector3 flat = playerPosition - transform.position;
            flat.y = 0f;
            if (flat.magnitude <= settings.slamAoERadius)
            {
                playerHealth.TakeDamage(settings.slamDamage * EnemyDamageModifier.m, transform.position, settings.slamKnockbackForce);
            }
        }
    }

    private void TryBodySlamContact(Vector3 playerPosition, Health playerHealth, bool isMoving)
    {
        if (!isMoving || settings.bodySlamDamage <= 0f || playerHealth == null) return;
        if (Time.time < nextBodySlamTime) return;

        Vector3 flat = playerPosition - transform.position;
        flat.y = 0f;
        if (flat.magnitude <= settings.bodySlamRadius)
        {
            nextBodySlamTime = Time.time + settings.bodySlamHitCooldown;
            playerHealth.TakeDamage(settings.bodySlamDamage * EnemyDamageModifier.m, transform.position, 4f);
        }
    }

    private void ExecuteSummonWave()
    {
        if (isDead) return;
        PruneDeadSummons();
        RebuildPoolCache();
        if (cachedPoolSpecs.Count == 0) return;

        int budget = stateMachine.Stage == AliceStage.Stage1
            ? settings.summonBudgetStage1
            : settings.summonBudgetStage2;

        List<AliceSummonSpec> chosen = AliceStateMachine.SelectSummons(
            cachedPoolSpecs,
            stateMachine.Stage,
            budget,
            aliveSummons.Count,
            settings.maxAliveSummons,
            count => UnityEngine.Random.Range(0, count));

        for (int i = 0; i < chosen.Count; i++)
        {
            GameObject prefab = FindPrefabForId(chosen[i].id);
            if (prefab == null) continue;

            Vector3 spawnPos = FindSafeSpawnNear(transform.position, settings.summonSpawnMinRadius, settings.summonSpawnMaxRadius);
            GameObject spawned = Instantiate(prefab, spawnPos, Quaternion.identity, transform.parent);
            NavMeshAgent minionAgent = spawned.GetComponent<NavMeshAgent>();
            if (minionAgent != null && minionAgent.isOnNavMesh) minionAgent.Warp(spawnPos);
            Health h = spawned.GetComponent<Health>();
            if (h != null) aliveSummons.Add(h);
            OnEnemySpawned?.Invoke(spawned);
        }
    }

    private Vector3 FindBestTeleportDestination(Vector3 playerPos)
    {
        Vector3 best = transform.position;
        float bestDistSq = -1f;
        float radius = settings.teleportSearchRadius;

        for (int ring = 0; ring < 3; ring++)
        {
            float r = ring == 0 ? radius * 0.95f : ring == 1 ? radius * 0.65f : radius * 0.35f;
            for (int i = 0; i < 16; i++)
            {
                float angle = (i / 16f) * Mathf.PI * 2f;
                Vector3 candidate = new Vector3(
                    playerPos.x + Mathf.Cos(angle) * r,
                    transform.position.y,
                    playerPos.z + Mathf.Sin(angle) * r);

                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
                    continue;

                if (!IsSafeTeleportPoint(hit.position))
                    continue;

                Vector3 d = hit.position - playerPos;
                d.y = 0f;
                if (d.sqrMagnitude > bestDistSq)
                {
                    bestDistSq = d.sqrMagnitude;
                    best = hit.position;
                }
            }
        }

        return best;
    }

    private bool IsSafeTeleportPoint(Vector3 point)
    {
        int count = Physics.OverlapSphereNonAlloc(
            point + Vector3.up * 0.55f,
            0.7f,
            overlapBuffer,
            ~0,
            QueryTriggerInteraction.Collide);

        int groundLayer = LayerMask.NameToLayer("Ground");
        int obstacleLayer = LayerMask.NameToLayer("Obstacle");

        for (int i = 0; i < count; i++)
        {
            Collider c = overlapBuffer[i];
            if (c == null || IsOwnCollider(c)) continue;
            if (c.GetComponentInParent<Player>() != null) continue;
            if (c.GetComponentInParent<Enemy>() != null) continue;
            if (c.gameObject.layer == groundLayer || c.CompareTag("Ground")) continue;
            if (c.GetComponentInParent<IPit>() != null || c.GetComponentInParent<IExplosive>() != null) return false;

            if (!c.isTrigger)
            {
                if (c.gameObject.layer == obstacleLayer || c.bounds.max.y > point.y + 0.15f)
                    return false;
            }
            else
            {
                string n = c.name;
                if (n.IndexOf("spike", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("trap", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("pit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("fire", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("hazard", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("bomb", StringComparison.OrdinalIgnoreCase) >= 0)
                    return false;
            }
        }

        return true;
    }

    private Vector3 FindSafeSpawnNear(Vector3 center, float minR, float maxR)
    {
        for (int attempt = 0; attempt < 12; attempt++)
        {
            float angle = UnityEngine.Random.value * Mathf.PI * 2f;
            float r = UnityEngine.Random.Range(minR, maxR);
            Vector3 candidate = new Vector3(
                center.x + Mathf.Cos(angle) * r,
                center.y,
                center.z + Mathf.Sin(angle) * r);

            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1.5f, NavMesh.AllAreas) && IsSafeTeleportPoint(hit.position))
                return hit.position;
        }

        return NavMesh.SamplePosition(center, out NavMeshHit fallback, 2f, NavMesh.AllAreas)
            ? fallback.position
            : center + transform.right * 2f;
    }

    private bool HasLineOfSightTo(Vector3 playerPos)
    {
        Vector3 origin = transform.position + Vector3.up * 1.0f;
        Vector3 target = playerPos + Vector3.up * 1.0f;
        Vector3 dir = target - origin;
        float dist = dir.magnitude;
        if (dist < 0.05f) return true;

        int hitCount = Physics.RaycastNonAlloc(origin, dir / dist, raycastBuffer, dist, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hitCount; i++)
        {
            Collider c = raycastBuffer[i].collider;
            if (c == null || IsOwnCollider(c)) continue;
            if (c.GetComponentInParent<Player>() != null) continue;
            if (c.GetComponentInParent<Enemy>() != null) continue;
            return false;
        }

        return true;
    }

    private bool IsOwnCollider(Collider c)
    {
        if (ownColliders == null) return false;
        for (int i = 0; i < ownColliders.Length; i++)
            if (ownColliders[i] == c) return true;
        return false;
    }

    private void MoveToward(Vector3 destination, float speed, float deltaTime)
    {
        if (navAgent != null && navAgent.enabled && navAgent.isOnNavMesh)
        {
            navAgent.isStopped = false;
            navAgent.speed = speed;
            navAgent.SetDestination(destination);
            FaceDirection(destination - transform.position, deltaTime);
        }
        else
        {
            Vector3 dir = FlatDirection(transform.position, destination);
            if (stateMachine.Phase == AlicePhase.Teleporting)
                MoveStepSafe(dir * (speed * deltaTime));
            else
                ApproachForStrike(lastPlayerPosition, dir, speed * deltaTime);
            FaceDirection(dir, deltaTime);
        }
    }

    private void SetAgentDestination(Vector3 destination, float speed)
    {
        if (navAgent != null && navAgent.enabled && navAgent.isOnNavMesh)
        {
            navAgent.isStopped = false;
            navAgent.speed = speed;
            navAgent.SetDestination(destination);
        }
    }

    private void StopAgent()
    {
        if (navAgent != null && navAgent.enabled && navAgent.isOnNavMesh)
        {
            navAgent.isStopped = true;
            navAgent.ResetPath();
        }
    }

    private void MoveStepSafe(Vector3 delta)
    {
        delta.y = 0f;
        float stepDist = delta.magnitude;
        if (stepDist < 0.0001f) return;

        if (navAgent != null && navAgent.enabled && navAgent.isOnNavMesh)
        {
            if (NavMesh.Raycast(transform.position, transform.position + delta, out NavMeshHit navHit, NavMesh.AllAreas))
                delta = delta.normalized * Mathf.Max(0f, navHit.distance - 0.1f);
            navAgent.Move(delta);
            return;
        }

        int hitCount = Physics.RaycastNonAlloc(transform.position + Vector3.up * 0.8f, delta / stepDist, raycastBuffer, stepDist + 0.35f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hitCount; i++)
        {
            Collider c = raycastBuffer[i].collider;
            if (c == null || IsOwnCollider(c)) continue;
            if (c.GetComponentInParent<Player>() != null || c.GetComponentInParent<Enemy>() != null) continue;
            return;
        }

        transform.position += delta;
    }

    private void FaceDirection(Vector3 dir, float deltaTime, float speedMultiplier = 1f)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
        float maxDeg = settings.rotationSpeedDegPerSec * speedMultiplier * Mathf.Max(deltaTime, 0.016f);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, maxDeg);
    }

    private static Vector3 FlatDirection(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        d.y = 0f;
        return d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.zero;
    }

    private void TriggerAnimator(string stateName)
    {
        if (visualTelegraphs == null) return;
        Animator anim = visualTelegraphs.ActiveAnimator;
        if (anim == null || anim.runtimeAnimatorController == null) return;
        if (anim.HasState(0, Animator.StringToHash(stateName)))
            anim.CrossFadeInFixedTime(stateName, 0.1f, 0);
    }

    private void HandleDamageTaken(float amount)
    {
        if (!initialized || isDead || stateMachine == null || health == null) return;

        if (visualTelegraphs != null) visualTelegraphs.FlashHit();
        stateMachine.NotifyDamageTaken(amount);

        // Health.png evaluates Stage 1 transition BEFORE Death. Health.TakeDamage calls OnDamageTaken
        // before checking _currentHealth <= 0, so clamping to >= 1f here prevents Stage 2 skip!
        if (stateMachine.Stage == AliceStage.Stage1 &&
            health.currentHealth <= health.maxHealth * settings.stage2HealthRatio)
        {
            if (health.currentHealth <= 0f)
                health.SetHealth(1f);

            health.SetStateInvulnerability(true);

            AliceEventFlags events = stateMachine.Tick(new AliceTickInput
            {
                deltaTime = 0f,
                distanceToPlayer = Vector3.Distance(transform.position, lastPlayerPosition),
                currentHealth = health.currentHealth,
                maxHealth = health.maxHealth,
                hasLineOfSight = true,
                playerInSight = true,
                random01 = UnityEngine.Random.value
            });

            HandleEvents(events, lastPlayerPosition, null);
        }
    }

    private void HandleDeath()
    {
        if (isDead) return;
        isDead = true;
        if (stateMachine != null) stateMachine.ForceKill();
        StopAgent();
        Sfx.Loop(this, SoundId.AliceRun, false);
        if (visualTelegraphs != null) visualTelegraphs.HideAllCombatTelegraphs();
        TriggerAnimator("die");
    }

    private void SubscribeHealth(bool subscribe)
    {
        if (health == null) return;
        health.OnDamageTaken.RemoveListener(HandleDamageTaken);
        health.OnDeath.RemoveListener(HandleDeath);
        if (subscribe)
        {
            health.OnDamageTaken.AddListener(HandleDamageTaken);
            health.OnDeath.AddListener(HandleDeath);
        }
    }

    private void RebuildPoolCache()
    {
        cachedPoolSpecs.Clear();
        if (settings == null || settings.summonPool == null) return;
        for (int i = 0; i < settings.summonPool.Count; i++)
            cachedPoolSpecs.Add(settings.summonPool[i].ToSpec());
    }

    private GameObject FindPrefabForId(string id)
    {
        if (settings == null || settings.summonPool == null) return null;
        for (int i = 0; i < settings.summonPool.Count; i++)
        {
            if (settings.summonPool[i].id == id)
                return settings.summonPool[i].prefab;
        }
        return null;
    }

    private void PruneDeadSummons()
    {
        for (int i = aliveSummons.Count - 1; i >= 0; i--)
        {
            Health h = aliveSummons[i];
            if (h == null || h.currentHealth <= 0f)
                aliveSummons.RemoveAt(i);
        }
    }
}
