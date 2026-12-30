using UnityEngine;

public class PowerUpHealthConcrete : PowerUpConcreteBase
{
    [SerializeField] private PlayerStatsManager playerStats;

    private void Awake()
    {
        if (playerStats == null) {
            playerStats = PlayerStatsManager.Instance;
        }
    }

    protected override void Apply(float htI)
    {
        // A heal happens once, when bought: re-applying the owned items must not heal again.
        if (PowerUpNotificator.InstanceP != null && PowerUpNotificator.InstanceP.IsReplaying) return;
        playerStats.Heal(htI);
    }
}