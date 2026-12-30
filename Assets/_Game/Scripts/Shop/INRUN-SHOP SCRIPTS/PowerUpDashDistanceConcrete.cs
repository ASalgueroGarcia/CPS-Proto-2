using UnityEngine;

public class PowerUpDashDistanceConcrete : PowerUpConcreteBase
{
    [SerializeField] private PlayerDashController dashController;

    protected override void Start()
    {
        base.Start();

        PlayerStatsManager s = PlayerStatsManager.Instance;
        if (s == null) return;

        for (int i = 0; i < s.InventoryItems.Count; i++)
        {
            PowerUpData powerUp = s.InventoryItems[i];
            if (powerUp == null || powerUp.effects == null)
            {
                continue;
            }

            for (int j = 0; j < powerUp.effects.Length; j++)
            {
                if (powerUp.effects[j].type == PowerUpData.PowerUpType.DashDistance)
                {
                    Apply(powerUp.effects[j].value);
                }
            }
        }
    }
    private void Awake()
    {
        if (dashController == null)
        {
            Player player = FindFirstObjectByType<Player>();
            if (player != null){
                dashController = player.Dash;
            }
        }
    }

    protected override void Apply(float m)
    {
        if (dashController == null)
        {
            Player player = FindFirstObjectByType<Player>();
            if (player != null){
                dashController = player.Dash;
            }
        }
        if (dashController != null)
        {
            dashController.MultiplyDashDistance(m);
        }
    }
}