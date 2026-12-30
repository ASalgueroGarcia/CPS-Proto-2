#if UNITY_EDITOR || DEVELOPMENT_BUILD
public sealed partial class AliceAttack : IEnemyAttackList
{
    private static readonly string[] DebugNames = { "Scythe", "Tea Gun", "Ground Slam", "Summon", "Burrow" };
    private static readonly AlicePhase[] DebugPhases =
    {
        AlicePhase.ScytheAttack, AlicePhase.TeaGunAttack, AlicePhase.SlammingAttack, AlicePhase.Summoning, AlicePhase.Teleporting
    };

    public string[] AttackNames => DebugNames;

    public float AttackReach => settings == null ? 0f
        : stateMachine != null && stateMachine.Stage == AliceStage.Stage2 ? settings.slamTriggerRange : settings.teaGunReach;

    public bool IsAttacking => stateMachine != null
        && stateMachine.Phase != AlicePhase.Idle
        && stateMachine.Phase != AlicePhase.Seeking
        && stateMachine.Phase != AlicePhase.Dead;

    public void StartAttack(Enemy owner, int index)
    {
        // Alice runs on her own state machine for as long as she is engaged: starting over would hide her telegraphs.
        if (owner.currentState != Enemy.EnemyState.Attack) owner.EngageWithWindup();
        HandleEvents(stateMachine.StartAttack(DebugPhases[index]), owner.PlayerTransform.position, owner.PlayerHealth);
    }
}
#endif
