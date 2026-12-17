using UnityEngine;

public class PowerUpNormalSpeedPercentageConcrete : PowerUpConcreteBase
{
    [SerializeField] private PlayerStatsManager playerStats;

    private void Awake()
    {
        if (playerStats == null)
        {
            playerStats = PlayerStatsManager.Instance;
        }
    }

    protected override void Apply(float percentage)
    {
        PlayerStatsManager stats = PlayerStatsManager.Instance;
        if (stats != null)
        {
            stats.MoreSpeedPercentage(percentage);
        }
    }
}
