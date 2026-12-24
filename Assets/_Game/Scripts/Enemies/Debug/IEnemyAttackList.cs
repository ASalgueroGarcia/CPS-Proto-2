#if UNITY_EDITOR || DEVELOPMENT_BUILD
/// <summary>
/// The attacks of an enemy, for the debug window (Tools/Debug/Enemigos) to start on demand.
/// Each attack strategy implements it in its own *.Debug.cs file. Editor only.
/// </summary>
public interface IEnemyAttackList
{
    /// <summary>Button labels, in the order <see cref="StartAttack"/> takes them.</summary>
    string[] AttackNames { get; }

    /// <summary>How far the enemy starts its attacks from, for the range rings.</summary>
    float AttackReach { get; }

    /// <summary>True from the warning of an attack until it is over.</summary>
    bool IsAttacking { get; }

    /// <summary>Starts an attack now, skipping cooldowns, chance and distance. It still plays its warning.</summary>
    void StartAttack(Enemy owner, int index);
}
#endif
