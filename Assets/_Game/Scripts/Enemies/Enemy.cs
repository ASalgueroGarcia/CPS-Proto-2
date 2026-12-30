using UnityEngine;
using UnityEngine.AI;
using Core.Utils;

[RequireComponent(typeof(Health))]
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(EnemyVisualFeedback))]
public partial class Enemy : MonoBehaviour
{
    public enum EnemyState { Patrol, Alert, Attack, Idle }

    [SerializeField] private EnemySettings settings = new EnemySettings();
    public EnemySettings Settings => settings;

    [Header("Attack Strategy")]
    [Tooltip("The attack behaviour component. Drag any MonoBehaviour that implements IEnemyAttackStrategy.")]
    [SerializeField] private MonoBehaviour attackStrategyComponent;

    [Header("Knockback")]
    [Tooltip("Leave empty to keep the plain Health knockback with no wall launch.")]
    [SerializeField] private EnemyLaunchSettings launchSettings;
    [Tooltip("Bosses tick this: with the knockback item a push into a pit kills the enemy outright, which must never end a boss fight.")]
    [SerializeField] private bool immuneToPitFalls;
    public bool ImmuneToPitFalls => immuneToPitFalls;

    /// <summary>Off for the test enemies of the debug window, so killing them gives no coins or tickets.</summary>
    public bool DropsLoot { get; set; } = true;

    [Header("State Tracker")]
    public EnemyState currentState = EnemyState.Patrol;

    [Header("Coin Drop")]
    [SerializeField] private GameObject coinPrefab;
    [Min(1)] [SerializeField] private int baseCoinDropAmount = 1;
    [Range(0f, 1f)] [SerializeField] private float baseCoinDropChance = 0.5f;

    public Health Health { get; private set; }
    public NavMeshAgent Agent { get; private set; }
    public Transform PlayerTransform { get; private set; }
    public Health PlayerHealth { get; private set; }

    public MeshRenderer MeshRenderer { get; private set; }
    public Color OriginalColor { get; private set; }
    public EnemyVisualFeedback VisualFeedback { get; private set; }
    public float AttackStateProgress => attackStateMachine?.StateProgress ?? 0f;
    public EnemyAttackStateMachine.State AttackPhase => attackStateMachine?.CurrentState ?? EnemyAttackStateMachine.State.Approaching;

    private float stateTimer;
    private bool isAware;
    private EnemyAttackStateMachine attackStateMachine;
    private IEnemyAttackStrategy attackStrategy;
    private EnemySounds sounds;

    private static float coinDropChanceBonus = 0f;
    private static float ticketDropChance;
    private static GameObject ticketDropPrefab;
    private static bool hasTicketDropChanceOverride;

    public static void SetEnemyCoinDropChance(float bonus)
    {
        coinDropChanceBonus += bonus;
    }

    public static void ResetEnemyCoinLoot()
    {
        coinDropChanceBonus = 0f;
    }

    public static void SetEnemyTicketDropChance(float dropChance, GameObject prefab)
    {
        ticketDropChance = Mathf.Clamp01(dropChance);
        ticketDropPrefab = prefab;
        hasTicketDropChanceOverride = true;
    }

    public static void ResetEnemyTicketLoot()
    {
        ticketDropChance = 0f;
        ticketDropPrefab = null;
        hasTicketDropChanceOverride = false;
    }

    private void Awake()
    {
        Health = GetComponent<Health>();
        Agent = GetComponent<NavMeshAgent>();
        MeshRenderer = GetComponentInChildren<MeshRenderer>();
        VisualFeedback = GetComponent<EnemyVisualFeedback>();
        VisualFeedback.Initialize(MeshRenderer);
        OriginalColor = VisualFeedback.BaseColor;

        // Skeletal animation if the prefab has an Animator with a controller; silently inert otherwise.
        gameObject.GetOrAddComponent<EnemyAnimatorDriver>().Initialize(this);

        attackStateMachine = new EnemyAttackStateMachine();
        ResolveAttackStrategy();
        ApplySettings();

        Health.OnDeath.AddListener(HandleDeath);
        Health.OnDamageTaken.AddListener(HandleDamageTaken);

        if (attackStrategy is IEnemySoundProfile profile)
        {
            sounds = profile.Sounds;
            Health.HurtSound = sounds.Hurt;
            Health.DeathSound = sounds.Death;
        }

        gameObject.GetOrAddComponent<EnemyUIAutoSetup>();
        if (launchSettings != null)
            gameObject.GetOrAddComponent<EnemyKnockback>().Initialize(this, launchSettings);
    }
    private void ResolveAttackStrategy()
    {
        if (attackStrategyComponent == null)
        {
            Debug.LogError($"[{name}] No attack strategy assigned! Add a MonoBehaviour component (e.g. MeleeAttack, DashAttack, RangedAttack) and drag it into the 'Attack Strategy' slot.", this);
            return;
        }

        attackStrategy = attackStrategyComponent as IEnemyAttackStrategy;
        if (attackStrategy == null)
        {
            Debug.LogError($"[{name}] Assigned strategy '{attackStrategyComponent.GetType().Name}' does not implement IEnemyAttackStrategy.", this);
        }
    }
    public void ApplySettings()
    {
        float modifiedMaxHealth = settings.maxHealth * EnemyHealthModifier.m;
        Health.maxHealth = modifiedMaxHealth;
        Health.currentHealth = modifiedMaxHealth;
        Agent.speed = settings.speed;

        float executeDuration = attackStrategy?.ExecutingDuration ?? 0f;
        attackStateMachine.Initialize(
            attackStrategy?.ApproachDuration ?? 0f,
            settings.windupDuration,
            executeDuration,
            settings.attackCooldown,
            settings.attackRange,
            settings.alertRange,
            settings.chaseLeashMultiplier
        );
    }

    private void Start()
    {
        var playerObject = FindFirstObjectByType<Player>();
        if (playerObject != null)
        {
            PlayerTransform = playerObject.transform;
            PlayerHealth = playerObject.GetComponent<Health>();
        }

        if (gameObject.layer == 0)
        {
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer != -1) gameObject.layer = enemyLayer;
        }

        GetNewPatrolTarget();
    }

    private void UpdateSoundLoops()
    {
        bool moving = Agent != null && Agent.enabled && Agent.velocity.sqrMagnitude > 0.05f;
        bool walking = moving && currentState == EnemyState.Patrol;
        bool chasing = moving && currentState == EnemyState.Attack;

        // One clip may serve both (the Caterpillar's worming).
        if (sounds.Walk == sounds.Chase) Sfx.Loop(this, sounds.Walk, walking || chasing);
        else
        {
            Sfx.Loop(this, sounds.Walk, walking);
            Sfx.Loop(this, sounds.Chase, chasing);
        }

        Sfx.Loop(this, sounds.Idle, true);
    }

    private void OnDisable()
    {
        Sfx.Loop(this, sounds.Walk, false);
        Sfx.Loop(this, sounds.Chase, false);
        Sfx.Loop(this, sounds.Idle, false);
    }

    private void Update()
    {
        UpdateSoundLoops();

        if (PlayerTransform == null || !PlayerTransform.gameObject.activeInHierarchy)
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            if (playerObject != null)
            {
                PlayerTransform = playerObject.transform;
                PlayerHealth = playerObject.GetComponent<Health>();
            }
        }

        if (PlayerTransform == null) return;

        float distanceToPlayer = Vector3.Distance(transform.position, PlayerTransform.position);
        ExecuteBehaviorLoop(distanceToPlayer);
    }

    private void ExecuteBehaviorLoop(float distanceToPlayer)
    {
        switch (currentState)
        {
            case EnemyState.Patrol:
                PatrolBehavior();
                if (distanceToPlayer <= settings.alertRange)
                {
                    isAware = true;
                    ChangeState(EnemyState.Alert);
                }
                break;

            case EnemyState.Alert:
                stateTimer -= Time.deltaTime;
                if (Mathf.FloorToInt(stateTimer * 10) % 2 == 0)
                    FlashColor(Color.yellow, 0.1f);

                if (stateTimer <= 0)
                    ChangeState(EnemyState.Attack);
                break;

            case EnemyState.Attack:
                if (attackStrategy == null) return;

                EnemyAttackStateMachine.State previousAttackState = attackStateMachine.CurrentState;
                bool stillEngaged = attackStateMachine.Tick(
                    distanceToPlayer,
                    attackStrategy.IsExecutionComplete,
                    attackStrategy.BeginsWindupAtAnyDistance,
                    settings.awarenessIsPermanent && isAware);
                if (!stillEngaged)
                {
                    ChangeState(EnemyState.Idle);
                    break;
                }

                if (attackStateMachine.CurrentState != previousAttackState)
                    NotifyAttackStateExit(previousAttackState);

                switch (attackStateMachine.CurrentState)
                {
                    case EnemyAttackStateMachine.State.Approaching:
                        attackStrategy.OnApproachTarget(this, distanceToPlayer);
                        break;
                    case EnemyAttackStateMachine.State.Windup:
                        attackStrategy.OnWindup(this);
                        break;
                    case EnemyAttackStateMachine.State.Executing:
                        attackStrategy.OnExecute(this, distanceToPlayer);
                        break;
                    case EnemyAttackStateMachine.State.Cooldown:
                        attackStrategy.OnCooldown(this, distanceToPlayer);
                        break;
                }
                break;

            case EnemyState.Idle:
                stateTimer -= Time.deltaTime;
                if (settings.awarenessIsPermanent && isAware)
                    ChangeState(EnemyState.Attack);
                else if (distanceToPlayer <= settings.alertRange)
                {
                    isAware = true;
                    ChangeState(EnemyState.Alert);
                }
                else if (stateTimer <= 0)
                    ChangeState(EnemyState.Patrol);
                break;
        }
    }

    public void ChangeState(EnemyState newState)
    {
        if (currentState == EnemyState.Attack)
            NotifyAttackStateExit(attackStateMachine.CurrentState);

        VisualFeedback.ClearTelegraph();
        currentState = newState;

        if (newState == EnemyState.Alert)
        {
            Agent.ResetPath();
            stateTimer = settings.alertDuration;
            FlashColor(Color.yellow, 0.5f);
        }
        else if (newState == EnemyState.Idle)
        {
            Agent.ResetPath();
            stateTimer = settings.idleDuration;
        }
        else if (newState == EnemyState.Patrol)
        {
            GetNewPatrolTarget();
        }
        else if (newState == EnemyState.Attack)
        {
            attackStateMachine.Reset();
        }
    }

    private void NotifyAttackStateExit(EnemyAttackStateMachine.State state)
    {
        VisualFeedback.ClearTelegraph();
        if (attackStrategy is IEnemyAttackStateExitHandler handler)
            handler.OnAttackStateExit(this, state);
    }

    private void PatrolBehavior()
    {
        Agent.speed = settings.PatrolSpeed;

        if (!Agent.pathPending && Agent.remainingDistance < 0.5f)
            ChangeState(EnemyState.Idle);
    }

    private void GetNewPatrolTarget()
    {
        Vector3 randomDirection = Random.insideUnitSphere * settings.roamRadius;
        randomDirection += transform.position;

        if (NavMesh.SamplePosition(randomDirection, out NavMeshHit hit, settings.roamRadius, 1))
        {
            Agent.SetDestination(hit.position);
        }
    }

    public void MoveTowards(Vector3 target, float moveSpeed)
    {
        Agent.speed = moveSpeed;
        Agent.SetDestination(target);
    }

    public void MoveAwayFrom(Vector3 target, float moveSpeed)
    {
        Vector3 direction = (transform.position - target).normalized;
        Vector3 fleePosition = transform.position + direction * 5f;

        if (NavMesh.SamplePosition(fleePosition, out NavMeshHit hit, 5f, NavMesh.AllAreas))
        {
            Agent.speed = moveSpeed;
            Agent.SetDestination(hit.position);
        }
    }

    public void FlashColor(Color color, float duration = 0.1f)
    {
        VisualFeedback.SetTelegraph(color, duration);
    }

    private void HandleDeath()
    {
        if (DropsLoot)
        {
            DropCoins();
            DropTickets();
        }
        Debug.Log($"{gameObject.name} killed.");
        Destroy(gameObject, 0.1f);
    }

    private void DropCoins()
    {
        if (coinPrefab == null)return;

        float dropChance = Mathf.Clamp01(baseCoinDropChance + coinDropChanceBonus);
        if (Random.value > dropChance)
        {
            return;
        }

        int amount = baseCoinDropAmount;
        for (int i = 0; i < amount; i++)
        {
            Vector3 offset = Random.insideUnitSphere * 0.5f;
            offset.y = Mathf.Abs(offset.y);
            Instantiate(coinPrefab, transform.position + offset, Quaternion.identity);
        }
    }

    private void DropTickets()
    {
        if (!hasTicketDropChanceOverride)
            return;

        if (ticketDropPrefab == null)
        {
            Debug.LogWarning($"[{name}] Ticket drop is enabled, but no ticket prefab is assigned.", this);
            return;
        }

        if (Random.value > ticketDropChance)
            return;

        Vector3 offset = Random.insideUnitSphere * 0.5f;
        offset.y = Mathf.Abs(offset.y);
        Instantiate(ticketDropPrefab, transform.position + offset, Quaternion.identity);
    }

    private void HandleDamageTaken(float damageAmount)
    {
        if (!settings.awarenessIsPermanent)
            return;

        isAware = true;

        if (currentState != EnemyState.Attack)
            ChangeState(EnemyState.Attack);
    }

    private void OnDestroy()
    {
        if (Health == null)
            return;

        Health.OnDeath.RemoveListener(HandleDeath);
        Health.OnDamageTaken.RemoveListener(HandleDamageTaken);
    }

    private void OnValidate()
    {
        settings ??= new EnemySettings();
        if (attackStrategyComponent != null && !(attackStrategyComponent is IEnemyAttackStrategy))
            Debug.LogWarning($"[{name}] Assigned strategy '{attackStrategyComponent.GetType().Name}' does not implement IEnemyAttackStrategy.", this);

    }
}
