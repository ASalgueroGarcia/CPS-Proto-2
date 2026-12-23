#if UNITY_EDITOR
public partial class DeckOfCardsAttack : IEnemyAttackList
{
    private static readonly string[] DebugNames = { "Sacar una carta" };

    public string[] AttackNames => DebugNames;
    public float AttackReach => cardSpawnRadius;
    public bool IsAttacking => GetComponent<Enemy>().IsInAttackPhase;

    /// <summary>The deck's own limits (cards alive, cards in total) still apply.</summary>
    public void StartAttack(Enemy owner, int index) => owner.EngageWithWindup();
}
#endif
