using UnityEngine;

public class PowerUpDisableHealthDropsConcrete : PowerUpConcreteBase
{
    [SerializeField] private PlayerStatsManager playerStats;

    private void Awake()
    {
        if (playerStats == null)
        {
            playerStats = PlayerStatsManager.Instance;
        }
    }

    protected override void Apply(float enabled)
    {
        PlayerStatsManager stats = playerStats != null ? playerStats : PlayerStatsManager.Instance;
        if (stats != null)
        {
            stats.DisableHealthDropsForRun(enabled);
        }
    }
}
