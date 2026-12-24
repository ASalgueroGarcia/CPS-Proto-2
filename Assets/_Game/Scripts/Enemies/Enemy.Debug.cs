#if UNITY_EDITOR || DEVELOPMENT_BUILD
/// <summary>Hooks for the enemies debug window (Tools/Debug/Enemies) and dev build companion.</summary>
public partial class Enemy
{
    public IEnemyAttackStrategy AttackStrategy => attackStrategy;

    /// <summary>Goes after the player at once, as if it had just noticed them.</summary>
    public void Engage()
    {
        isAware = true;
        ChangeState(EnemyState.Attack);
    }

    /// <summary>Skips the approach: the warning of the next attack starts now.</summary>
    public void EngageWithWindup()
    {
        Engage();
        attackStateMachine.StartWindup();
    }

    /// <summary>
    /// Makes edited settings count now: HP, speed and attack timings are copied at spawn. Keeps the
    /// share of HP left and drops the attack in progress.
    /// </summary>
    public void Retune()
    {
        float share = Health.maxHealth > 0f ? Health.currentHealth / Health.maxHealth : 1f;
        if (currentState == EnemyState.Attack) NotifyAttackStateExit(attackStateMachine.CurrentState);
        ApplySettings();
        Health.currentHealth = Health.maxHealth * share;
    }

    /// <summary>True from the warning of an attack until its execution ends.</summary>
    public bool IsInAttackPhase => currentState == EnemyState.Attack
        && (AttackPhase == EnemyAttackStateMachine.State.Windup || AttackPhase == EnemyAttackStateMachine.State.Executing);
}
#endif
