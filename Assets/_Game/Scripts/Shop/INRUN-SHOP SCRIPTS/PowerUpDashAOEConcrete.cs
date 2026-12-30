using UnityEngine;

public class PowerUpDashAOEConcrete : PowerUpConcreteBase
{
[SerializeField] private PlayerDashController dController;

    private void Awake()
    {
        if (dController == null)
        {
            Player player = FindFirstObjectByType<Player>();

            if (player != null)
            {
                dController = player.Dash;
            }
        }
    }

    protected override void Start()
    {
        base.Start();

        PlayerStatsManager stats = PlayerStatsManager.Instance;
        if (stats == null)return;

        for (int i = 0; i < stats.InventoryItems.Count; i++)
        {
            PowerUpData powerUp = stats.InventoryItems[i];
            if (powerUp == null || powerUp.effects == null)continue;

            for (int j = 0; j < powerUp.effects.Length; j++)
            {
                // AOE.
                PowerUpData.PowerUpEffect effect = powerUp.effects[j];
                if (effect.type == PowerUpData.PowerUpType.DashAOEEffect)
                {
                    Apply(effect.value);
                }
            }
        }
    }

    protected override void Apply(float damage)
    {
        if (dController == null)
        {
            Player player = FindFirstObjectByType<Player>();
            if (player != null)
            {
                dController = player.Dash;
            }
        }

        if (dController == null)
        {
            return;
        }

        dController.SetDashAOEDamage(damage);
    }
}