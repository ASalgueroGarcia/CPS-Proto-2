#if UNITY_EDITOR || DEVELOPMENT_BUILD
public partial class CaterpillarAttack : IEnemyAttackList
{
    private static readonly string[] DebugNames = { "Slam" };

    public string[] AttackNames => DebugNames;
    public float AttackReach => settings != null ? settings.attackRange : 0f;

    public bool IsAttacking => CurrentPhase == CaterpillarPhase.Windup
        || CurrentPhase == CaterpillarPhase.Slam
        || CurrentPhase == CaterpillarPhase.Split
        || CurrentPhase == CaterpillarPhase.Reform;

    public void StartAttack(Enemy owner, int index)
    {
        owner.Engage();
        stateMachine.StartWindup(transform.position, owner.PlayerTransform.position);
    }
}
#endif
