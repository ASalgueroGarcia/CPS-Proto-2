using UnityEngine;

public class PowerUpDashCooldownConcrete : PowerUpConcreteBase
{
    private PlayerDashController Dcontroller;

    protected override void Start()
    {
        base.Start();

        // reapply in new room.
        PlayerStatsManager stats = PlayerStatsManager.Instance;
        if (stats == null) return;

        for (int i = 0; i < stats.InventoryItems.Count; i++)
        {
            PowerUpData powerUp = stats.InventoryItems[i];
            if (powerUp == null || powerUp.effects == null) continue;

            for (int j = 0; j < powerUp.effects.Length; j++)
            {
                if (powerUp.effects[j].type == EffectType)
                {
                    Apply(powerUp.effects[j].value);
                }
            }
        }
    }

    protected override void Apply(float S)
    {
        if (Dcontroller == null)
        {
            Player player = FindFirstObjectByType<Player>();
            if (player != null)
            {
                Dcontroller = player.Dash;
            }
        }

        if (Dcontroller != null)
        {
            Dcontroller.DashCooldown(S);
        }
    }
}