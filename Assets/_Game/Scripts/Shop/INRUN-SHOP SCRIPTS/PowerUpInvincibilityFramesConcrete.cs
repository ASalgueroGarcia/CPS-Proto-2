using UnityEngine;

public class PowerUpInvincibilityFramesConcrete : PowerUpConcreteBase
{
    private Player p;
    protected override void Start()
    {
        base.Start();

        PlayerStatsManager stats = PlayerStatsManager.Instance;
        if (stats == null)return;

        for (int i = 0; i < stats.InventoryItems.Count; i++)
        {
            PowerUpData powerUp = stats.InventoryItems[i];
            if (powerUp == null || powerUp.effects == null){
                continue;
            }
            
            for (int j = 0; j < powerUp.effects.Length; j++)
            {
                if (powerUp.effects[j].type == EffectType)
                {
                    Apply(powerUp.effects[j].value);
                }
            }
        }
    }

    protected override void Apply(float multiplier)
    {
        if (p == null)
        {
            p = FindFirstObjectByType<Player>();
        }

        if (p != null)
        {
            p.MultiplyHitInvulnerability(multiplier);
        }
    }
}