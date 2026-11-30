using UnityEngine;

public class PowerUpHealthDropChanceConcrete : PowerUpConcreteBase
{
    [SerializeField] private PlayerStatsManager playerStats;
    private void Awake()
    {
        if (playerStats == null)
        {
            playerStats = PlayerStatsManager.Instance;
        }
    }

    protected override void Apply(float chanceB)
    {
        playerStats.MoreHealthDropChance(chanceB);
    }
}
