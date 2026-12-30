#if UNITY_EDITOR || DEVELOPMENT_BUILD
public partial class FlowerAttack : IEnemyAttackList
{
    private static readonly string[] DebugNames = { "Bite", "Shot", "Pollen", "Burrow" };
    private static readonly FlowerAction[] DebugActions =
    {
        FlowerAction.Bite, FlowerAction.NormalShot, FlowerAction.PollinatingShot, FlowerAction.Burrow
    };

    public string[] AttackNames => DebugNames;
    public float AttackReach => settings != null ? settings.projectileRange : 0f;

    // Between attacks the flower keeps going through empty windups: only a chosen action counts.
    public bool IsAttacking => currentAction != FlowerAction.Idle && GetComponent<Enemy>().IsInAttackPhase;

    public void StartAttack(Enemy owner, int index)
    {
        owner.EngageWithWindup();
        // OnWindup only decides when it has no action yet.
        currentAction = DebugActions[index];
        phaseTimer = 0f;
        executeFired = false;
        actionFinished = false;
    }
}
#endif
