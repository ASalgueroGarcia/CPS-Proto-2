#if UNITY_EDITOR || DEVELOPMENT_BUILD
public partial class CardChargeAttack : IEnemyAttackList
{
    private static readonly string[] DebugNames = { "Charge" };

    public string[] AttackNames => DebugNames;
    public float AttackReach => chargeRange;
    public bool IsAttacking => GetComponent<Enemy>().IsInAttackPhase;

    public void StartAttack(Enemy owner, int index) => owner.EngageWithWindup();
}
#endif
