#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Core.Utils;
using UnityEngine;
using UnityEngine.AI;

public enum EnemyDebugMode
{
    /// <summary>The enemy as it plays in the game.</summary>
    Normal,

    /// <summary>It attacks from its spot. Attacks that travel (a charge, a burrow) bring it back afterwards.</summary>
    Anchored,

    /// <summary>It neither moves nor attacks, but takes hits and knockback.</summary>
    Statue
}

/// <summary>
/// Holds one enemy still for testing (Tools/Debug/Enemies), starts its attacks on demand and
/// measures the damage it takes. Added in Play Mode only, never saved in a prefab.
/// Runs before Enemy, so a statue that knockback has just re-enabled freezes before it acts.
/// </summary>
[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(Enemy))]
public class EnemyDebugControl : MonoBehaviour
{
    // An attack that has not started by then never will (too far away, dead...).
    private const float AttackStartTimeout = 1f;
    private const float AnchorSlack = 0.02f;

    private Enemy _enemy;
    private EnemyKnockback _knockback;
    private EnemyRangeRings _rings;
    private EnemyDebugMode _mode;
    private Vector3 _anchor;
    private bool _attackRequested;
    private bool _attackStarted;
    private float _attackRequestedAt;
    private bool _showRanges;
    private bool _refilled;

    public EnemyDamageMeter Meter { get; } = new EnemyDamageMeter();
    public Enemy Enemy => _enemy;

    /// <summary>The prefab this enemy was made from, when the debug window made it.</summary>
    public GameObject SourcePrefab { get; set; }

    /// <summary>
    /// Refills the HP when it runs out instead of ignoring damage, so hits, flashes and the meter
    /// still work. A fall into a pit still kills it.
    /// </summary>
    public bool Immortal { get; set; }

    public EnemyDebugMode Mode
    {
        get => _mode;
        set
        {
            if (_mode == value) return;
            _mode = value;
            _anchor = transform.position;
            _attackRequested = false;
            // The statue freezes in Update, once the attack in progress is over.
            if (value != EnemyDebugMode.Statue && !IsLaunched) _enemy.enabled = true;
        }
    }

    public bool ShowRanges
    {
        get => _showRanges;
        set
        {
            _showRanges = value;
            if (value && _rings == null) _rings = EnemyRangeRings.Create(_enemy);
            if (_rings != null) _rings.gameObject.SetActive(value);
        }
    }

    public string[] AttackNames => Attacks != null ? Attacks.AttackNames : System.Array.Empty<string>();
    public bool IsAttacking => Attacks != null && Attacks.IsAttacking;

    private IEnemyAttackList Attacks => _enemy.AttackStrategy as IEnemyAttackList;

    // Enemy adds its knockback in Awake, which may run after this one.
    private bool IsLaunched
    {
        get
        {
            if (_knockback == null) _knockback = GetComponent<EnemyKnockback>();
            return _knockback != null && _knockback.IsLaunched;
        }
    }

    public static EnemyDebugControl For(Enemy enemy) => enemy.gameObject.GetOrAddComponent<EnemyDebugControl>();

    private void Awake()
    {
        _enemy = GetComponent<Enemy>();
        _anchor = transform.position;
        _enemy.Health.OnDamageTaken.AddListener(HandleDamage);
        _enemy.Health.OnHealthChanged.AddListener(HandleHealthChanged);
    }

    private void OnDestroy()
    {
        if (_rings != null) Destroy(_rings.gameObject);
        if (_enemy == null || _enemy.Health == null) return;
        _enemy.Health.OnDamageTaken.RemoveListener(HandleDamage);
        _enemy.Health.OnHealthChanged.RemoveListener(HandleHealthChanged);
    }

    /// <summary>Starts one of <see cref="AttackNames"/>. A statue plays that attack once and freezes again.</summary>
    public bool StartAttack(int index)
    {
        if (Attacks == null || index < 0 || index >= AttackNames.Length) return false;
        if (IsLaunched || _enemy.PlayerTransform == null) return false;

        if (_mode == EnemyDebugMode.Statue && !_attackRequested) _anchor = transform.position;
        _attackRequested = true;
        _attackStarted = false;
        _attackRequestedAt = Time.time;
        _enemy.enabled = true;
        Attacks.StartAttack(_enemy, index);
        return true;
    }

    private void Update()
    {
        // Again, for the listeners (the HP bar) that were told about the 0 after the refill.
        if (_refilled)
        {
            _refilled = false;
            _enemy.Health.ResetHealth();
        }

        if (IsLaunched) return;

        TrackRequestedAttack();
        if (_mode == EnemyDebugMode.Statue && _enemy.enabled && !_attackRequested && !IsAttacking) Freeze();
    }

    // After every movement of the frame: the strategies move in Update, the agent before LateUpdate.
    private void LateUpdate()
    {
        if (_mode != EnemyDebugMode.Anchored || IsLaunched || IsAttacking || _attackRequested) return;
        HoldAnchor();
    }

    private void TrackRequestedAttack()
    {
        if (!_attackRequested) return;

        if (IsAttacking)
        {
            _attackStarted = true;
            return;
        }

        if (!_attackStarted && Time.time - _attackRequestedAt < AttackStartTimeout) return;
        _attackRequested = false;
        if (_mode == EnemyDebugMode.Statue && _attackStarted) HoldAnchor();
    }

    private void Freeze()
    {
        // Leaves the attack cycle cleanly: telegraphs off, props back in hand.
        _enemy.ChangeState(Enemy.EnemyState.Idle);
        _enemy.enabled = false;
        StopAgent();
    }

    private void HoldAnchor()
    {
        NavMeshAgent agent = _enemy.Agent;
        Vector3 offset = transform.position - _anchor;
        offset.y = 0f;

        if (offset.magnitude > AnchorSlack)
        {
            if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh) agent.Warp(_anchor);
            else transform.position = _anchor;
        }

        StopAgent();
    }

    // No velocity left: the animator would walk on the spot.
    private void StopAgent()
    {
        NavMeshAgent agent = _enemy.Agent;
        if (agent == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh) return;
        agent.ResetPath();
        agent.velocity = Vector3.zero;
    }

    private void HandleDamage(float damage) => Meter.Add(damage, Time.time);

    // Before OnDamageTaken and before the death check of Health.TakeDamage, so nobody sees the 0.
    private void HandleHealthChanged(float current, float max)
    {
        if (!Immortal || current > 0f || max <= 0f) return;
        _refilled = true;
        _enemy.Health.ResetHealth();
    }
}
#endif
