using UnityEngine;

public class PowerUpTrapInmulnerabilityConcrete : PowerUpConcreteBase
{
    [SerializeField] private PlayerStatsManager playerStats;

    [Header("Trap Protection Settings")]
    [SerializeField] private float enemyDamageMultiplier = 0.75f;

    private void Awake()
    {
        if (playerStats == null)
        {
            playerStats = PlayerStatsManager.Instance;
        }
    }

    protected override void Apply(float value)
    {
        PlayerStatsManager stats = PlayerStatsManager.Instance;

        if (stats == null)
        {
            Debug.LogError(
                "PlayerStatsManager no encontrado.",
                this);
            return;
        }

        stats.SetTrapInmunity(value > 0f);
        stats.SetEnemyGetMoreTrapsDamage(enemyDamageMultiplier);
    }
}