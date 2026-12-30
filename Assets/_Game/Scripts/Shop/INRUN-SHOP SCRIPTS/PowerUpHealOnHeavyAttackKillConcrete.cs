using UnityEngine;

public class PowerUpHealOnHeavyAttackKillConcrete : PowerUpConcreteBase
{
    [SerializeField] private ScissorsWeapon scissors;
    private float healAmount = 0f;//stacks
    private bool subscribed = false;

    protected override void OnEnable()
    {
        base.OnEnable();
        if (healAmount > 0f)
        {
            Subscribe();
        }
    }
    protected override void Start()
    {
        base.Start();

        // New scene -> reapply the items the player already has.
        PlayerStatsManager stats = PlayerStatsManager.Instance;
        if (stats == null) return;

        for (int i = 0; i < stats.InventoryItems.Count; i++)
        {
            PowerUpData powerUp = stats.InventoryItems[i];
            if (powerUp == null || powerUp.effects == null){
                continue;
            }
            for (int j = 0; j < powerUp.effects.Length; j++)
            {
                if (powerUp.effects[j].type == PowerUpData.PowerUpType.HealOnHeavyAttackKill)
                {
                    Apply(powerUp.effects[j].value);
                }
            }
        }
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        Unsubscribe();
    }

    protected override void Apply(float value)
    {
        healAmount += value;
        Subscribe();
    }

    // Still subscribed, but HandleHeavyKill does nothing at 0 heal.
    public override void ResetEffect()
    {
        healAmount = 0f;
    }

    private void Subscribe()
    {
        if (subscribed){
            return;
        }
        if (scissors == null)
        {
            scissors = FindFirstObjectByType<ScissorsWeapon>();
        }
        if (scissors == null){
            return;
        }

        scissors.OnHeavyAttackKillEnemy += HandleHeavyKill;
        subscribed = true;
    }

    private void Unsubscribe()
    {
        if (subscribed && scissors != null)
        {
            scissors.OnHeavyAttackKillEnemy -= HandleHeavyKill;
        }
        subscribed = false;
    }

    private void HandleHeavyKill(Health enemy)
    {
        if (healAmount <= 0f){
            return;
        }
        
        PlayerStatsManager stats = PlayerStatsManager.Instance;
        if (stats != null)
        {
            stats.Heal(healAmount);
        }
    }
}