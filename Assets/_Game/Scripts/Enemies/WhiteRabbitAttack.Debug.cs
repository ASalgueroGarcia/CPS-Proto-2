#if UNITY_EDITOR || DEVELOPMENT_BUILD
public partial class WhiteRabbitAttack : IEnemyAttackList
{
    private static readonly string[] DebugNames = { "Watch", "Bomb" };

    public string[] AttackNames => DebugNames;
    public float AttackReach => GetComponent<Enemy>().Settings.attackRange;
    public bool IsAttacking => GetComponent<Enemy>().IsInAttackPhase;

    public void StartAttack(Enemy owner, int index)
    {
        owner.EngageWithWindup();
        // OnWindup rolls for the bomb on its first frame only: mark it as begun, with the attack picked.
        windupStarted = true;
        useBomb = index == 1;
    }
}
#endif
