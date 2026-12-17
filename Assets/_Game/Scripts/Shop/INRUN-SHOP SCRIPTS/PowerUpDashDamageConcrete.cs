using UnityEngine;

public class PowerUpDashDamageConcrete : PowerUpConcreteBase
{
    [SerializeField] private PlayerDashController dashController;

    private void Awake()
    {
        if (dashController == null)
        {
            Player player = FindFirstObjectByType<Player>();
            if (player != null)
            {
                dashController = player.Dash;
            }
        }
    }
protected override void Start()
{
    base.Start();

    PlayerStatsManager stats = PlayerStatsManager.Instance;
    if (stats == null) return;

    for (int i = 0; i < stats.InventoryItems.Count; i++)
    {
        PowerUpData powerUp = stats.InventoryItems[i];
        if (powerUp == null || powerUp.effects == null) continue;

        for (int j = 0; j < powerUp.effects.Length; j++)
        {
            PowerUpData.PowerUpEffect effect = powerUp.effects[j];
            if (effect.type == PowerUpData.PowerUpType.DashDamage)
            {
                Apply(effect.value);
            }
        }
    }
}
    protected override void Apply(float damage)
    {
        if (dashController == null)
        {
            Player player = FindFirstObjectByType<Player>();
            if (player != null) dashController = player.Dash;
        }

        if (dashController != null){
            dashController.SetDashDamage(damage);
        }
    }
}
