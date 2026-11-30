using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Drives an enemy's Animator from the shared Enemy behaviour so every animated enemy gets the
/// same walk / attack / die vocabulary without per-enemy code. Added to every Enemy by
/// <see cref="Enemy"/>; when there is no Animator or no controller it simply no-ops via
/// <see cref="IsDriving"/> and costs one null check per frame.
///
/// State lookup: the serialized name fields win (they can be filled once a driver is added to a
/// prefab in the Inspector), otherwise the states of the bound controller are probed by role
/// (idle / walk / run / spot / windup / attack / damaged / die). State names equal the clip
/// names, which is how the wiring tool builds the controllers. Cross-fades are only issued when
/// the target state changes.
///
/// Known gaps: HandleDeath destroys the body 0.1s in, so the die clip barely shows (lingering is
/// a gameplay-timing decision that is not made yet). The Caterpillar has no idle clip, so while
/// it stands still it walks in place until the artist bakes an idle.
/// </summary>
public class EnemyAnimatorDriver : MonoBehaviour
{
    [Tooltip("State name overrides. Left empty, states are auto-matched by role from the controller.")]
    [SerializeField] private string idleState;
    [SerializeField] private string walkState;
    [SerializeField] private string runState;
    [SerializeField] private string alertState;
    [SerializeField] private string windupState;
    [SerializeField] private string attackState;
    [SerializeField] private string damagedState;
    [SerializeField] private string dieState;

    [Header("Blending")]
    [SerializeField, Min(0f)] private float crossFade = 0.15f;
    [Tooltip("Agent speed at or above which the run clip wins over the walk clip.")]
    [SerializeField, Min(0f)] private float runSpeed = 5f;
    [SerializeField, Min(0f)] private float moveSpeedThreshold = 0.15f;
    [Tooltip("Seconds the damaged clip plays before locomotion takes over.")]
    [SerializeField, Min(0f)] private float damagedLock = 0.25f;

    private static readonly Dictionary<string, string[]> RoleCandidates = new Dictionary<string, string[]>
    {
        // Roles that only some enemies have clips for; a role with no state is simply never played.
        // Probed with Animator.HasState against every state-name convention in the wired controllers.
        // The "Armature|" fallbacks cover Flower bakes that only carry prefixed takes.
        ["idle"] = new[] { "idle", "CARD idle", "Idle", "Armature|idle" },
        ["walk"] = new[] { "Walk", "CARD walk", "walk", "Hop", "hop" },
        ["run"] = new[] { "CARD run", "Run", "run" },
        ["alert"] = new[] { "CARD spot", "Spot", "spot" },
        ["windup"] = new[] { "CARD open mouth", "open mouth", "Into_Ground", "Armature|Into_Ground", "Take_Bomb" },
        ["attack"] = new[] { "CARD attack", "attack", "Bite", "Armature|Bite", "Throw_bomb", "Spawn enemy" },
        ["damaged"] = new[] { "CARD Damaged", "Damaged", "damaged", "Damage", "Armature|damaged" },
        ["die"] = new[] { "Die", "die", "CARD die", "Armature|die" },
    };

    private Enemy enemy;
    private Animator animator;
    private float damagedUntil;
    private bool died;
    private int currentHash;

    public Animator Animator => animator;
    public bool IsDriving => animator != null && animator.runtimeAnimatorController != null && !died;

    public void Initialize(Enemy owner)
    {
        enemy = owner;
        // Prefer the root animator, then the ACTIVE model animator (a prefab can carry disabled
        // duplicate models, and their animators must not win the binding).
        if (animator == null) animator = GetComponent<Animator>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator == null) animator = GetComponentInChildren<Animator>(true);
        if (IsDriving) DiscoverStates();

        if (enemy != null && enemy.Health != null)
        {
            enemy.Health.OnDeath.AddListener(HandleDeath);
            enemy.Health.OnDamageTaken.AddListener(HandleDamaged);
        }
    }

    /// <summary>Roles are probed against the bound controller with Animator.HasState, so no
    /// editor-only controller introspection is needed at runtime. HasState expects the FULL state
    /// path ("Base Layer.<name>"), while CrossFade takes the short name. The serialized override
    /// on the prefab wins over every candidate.</summary>
    private void DiscoverStates()
    {
        foreach (KeyValuePair<string, string[]> role in RoleCandidates)
        {
            if (!string.IsNullOrEmpty(GetRoleName(role.Key))) continue;
            string match = role.Value.FirstOrDefault(candidate =>
                animator.HasState(0, Animator.StringToHash($"Base Layer.{candidate}")));
            if (match != null) SetRoleName(role.Key, match);
        }
    }

    private string GetRoleName(string role) => role switch
    {
        "idle" => idleState,
        "walk" => walkState,
        "run" => runState,
        "alert" => alertState,
        "windup" => windupState,
        "attack" => attackState,
        "damaged" => damagedState,
        "die" => dieState,
        _ => null,
    };

    private void SetRoleName(string role, string value)
    {
        switch (role)
        {
            case "idle": idleState = value; break;
            case "walk": walkState = value; break;
            case "run": runState = value; break;
            case "alert": alertState = value; break;
            case "windup": windupState = value; break;
            case "attack": attackState = value; break;
            case "damaged": damagedState = value; break;
            case "die": dieState = value; break;
        }
    }

    private void LateUpdate()
    {
        if (!IsDriving) return;
        if (Time.time < damagedUntil) return;

        CrossFade(ResolveState(), crossFade);
    }

    private string ResolveState()
    {
        if (enemy == null) return null;

        if (enemy.currentState == Enemy.EnemyState.Alert && !string.IsNullOrEmpty(alertState))
            return alertState;

        if (enemy.currentState == Enemy.EnemyState.Attack)
        {
            switch (enemy.AttackPhase)
            {
                case EnemyAttackStateMachine.State.Windup:
                    if (!string.IsNullOrEmpty(windupState)) return windupState;
                    break;
                case EnemyAttackStateMachine.State.Executing:
                    if (!string.IsNullOrEmpty(attackState)) return attackState;
                    break;
            }
        }

        float speed = enemy.Agent != null ? enemy.Agent.velocity.magnitude : 0f;
        if (speed < moveSpeedThreshold)
            return !string.IsNullOrEmpty(idleState) ? idleState : walkState;

        if (!string.IsNullOrEmpty(runState) && speed >= runSpeed) return runState;
        return !string.IsNullOrEmpty(walkState) ? walkState : idleState;
    }

    private void CrossFade(string stateName, float fade)
    {
        if (string.IsNullOrEmpty(stateName)) return;

        int hash = Animator.StringToHash(stateName);
        if (hash == currentHash) return;
        currentHash = hash;
        animator.CrossFade(hash, fade);
    }

    private void HandleDeath()
    {
        died = true;
        CrossFade(dieState, 0.05f);
    }

    private void HandleDamaged(float damage)
    {
        if (died || string.IsNullOrEmpty(damagedState)) return;

        CrossFade(damagedState, 0.05f);
        damagedUntil = Time.time + damagedLock;
    }

    private void OnDestroy()
    {
        if (enemy == null || enemy.Health == null) return;

        enemy.Health.OnDeath.RemoveListener(HandleDeath);
        enemy.Health.OnDamageTaken.RemoveListener(HandleDamaged);
    }
}
