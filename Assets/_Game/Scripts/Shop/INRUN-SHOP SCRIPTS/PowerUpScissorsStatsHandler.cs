using UnityEngine;
// This script is the single place where scissors stats from items are calculated.
// Every time an item is bought -> it resets all multipliers to x1 and sends the final result to ScissorsWeapon -> synergy of items.

public class PowerUpScissorsStatsHandler : MonoBehaviour, IPowerUp
{
    private ScissorsWeapon sc;
    private void OnEnable()
    {
        Register();
    }

    private void Start()
    {
        Register();
        Recalculate();//if new scene -> reapply everything
    }

    private void OnDisable()
    {
        if (PowerUpNotificator.InstanceP != null)
        {
            PowerUpNotificator.InstanceP.Detach(this);
        }
    }
    private void Register()
    {
        if (PowerUpNotificator.InstanceP != null)
        {
            PowerUpNotificator.InstanceP.Attach(this);
        }
    }

    // The bought item is already in the inventory when this is called.
    public void OnPowerUpBuy(PowerUpData d)
    {
        Recalculate();
    }

    // Recalculate starts from x1 and reads the inventory, so it is its own reset: with no
    // items left there is no OnPowerUpBuy to bring the scissors back to their base stats.
    public void ResetEffect()
    {
        Recalculate();
    }

    public void Recalculate()
    {
        
        if (sc == null){
            sc = FindFirstObjectByType<ScissorsWeapon>();
        }

        PlayerStatsManager stats = PlayerStatsManager.Instance;
        if (stats == null) return;

        float heavyCooldown = 1f;
        float heavyDamage = 1f; 
        float heavyRange = 1f;
        float normalCooldown = 1f;
        float normalDamage = 1f;
        float critChance = 1f;
        float comboStepBonus = 0f;
        bool knockIntoPits = false;

        for (int i = 0; i < stats.InventoryItems.Count; i++)
        {
            PowerUpData item = stats.InventoryItems[i];
            if (item == null || item.effects == null) continue;

            for (int j = 0; j < item.effects.Length; j++)
            {
                PowerUpData.PowerUpEffect e = item.effects[j];

                switch (e.type)
                {
                    case PowerUpData.PowerUpType.HeavyAttackCooldownMultiplier:  
                        heavyCooldown*= e.value; 
                    break;
                    case PowerUpData.PowerUpType.HeavyAttackDamageMultiplier:    
                        heavyDamage *= e.value;
                    break;
                    case PowerUpData.PowerUpType.HeavyAttackRangeMultiplier:     
                        heavyRange *= e.value; 
                    break;
                    case PowerUpData.PowerUpType.NormalAttackCooldownMultiplier: 
                        normalCooldown *= e.value; 
                    break;
                    case PowerUpData.PowerUpType.NormalAttackDamageMultiplier:   
                        normalDamage *= e.value; 
                    break;
                    case PowerUpData.PowerUpType.CritChanceMultiplier:           
                        critChance *= e.value; 
                    break;
                    case PowerUpData.PowerUpType.NormalAttackComboStep:          
                        comboStepBonus += e.value;
                    break;
                    case PowerUpData.PowerUpType.KnockbackIntoPits:
                        knockIntoPits |= e.value > 0f;
                    break;
                }
            }
        }
        // How hard enemies are pushed belongs to each weapon; the item only lets the push carry them into a pit.
        EnemyKnockback.KnockIntoPits = knockIntoPits;

        if (sc == null) return;
        sc.SetSpecialCooldownMultiplier(heavyCooldown);
        sc.SetSpecialDamageMultiplier(heavyDamage);
        sc.SetSpecialRangeMultiplier(heavyRange);
        sc.SetNormalAttackCooldownMultiplier(normalCooldown);
        sc.SetNormalAttackDamageMultiplier(normalDamage);
        sc.SetCritChanceMultiplier(critChance);
        sc.SetComboStepDamageBonus(comboStepBonus);
    }
}