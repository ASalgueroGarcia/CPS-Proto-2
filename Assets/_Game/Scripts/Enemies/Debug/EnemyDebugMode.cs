#if UNITY_EDITOR || DEVELOPMENT_BUILD
public enum EnemyDebugMode
{
    /// <summary>The enemy as it plays in the game.</summary>
    Normal,

    /// <summary>It attacks from its spot. Attacks that travel (a charge, a burrow) bring it back afterwards.</summary>
    Anchored,

    /// <summary>It neither moves nor attacks, but takes hits and knockback.</summary>
    Statue
}
#endif
