using UnityEngine;
using System.Collections.Generic;

// PLAYER MANAGER FOR THE STATS OF THE PLAYER W THE ITEMS TOO.
public class PlayerStatsManager : MonoBehaviour
{
    public static PlayerStatsManager Instance { get; private set; }

    // REFS.
    private Health healthPlayer;
    private Player playerController;

    // ENEMY.
    private float enemyCoinAmountMultiplier = 1f;
    private float enemyCoinDropChanceMultiplier = 1f;
    public float EnemyCoinAmountMultiplier =>enemyCoinAmountMultiplier;
    public float EnemyCoinDropChanceMultiplier =>enemyCoinDropChanceMultiplier;
    // HEALTH.
    private float currentHealth;
    private float maxHealth;
    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;

    // CURRENCY.
    private int currentCoins = 0;
    public int CurrentCoins => currentCoins;

    // DAMAGE.
    private float currentNormalDamage;
    private float currentCriticalDamage;
    private float currentSpecialDamage;
    private float currentCritChance;
    private float currentAttackSpeed;

    // SPEED.
    private float currentSpeed;
    private float currentDashSpeed;
    private float healthDropChanceBonus;
    private float enemyTrapDamageMultiplier = 1f;
    private bool disableHealthDrops;
    public float HealthDropChanceBonus => healthDropChanceBonus;

    // How many items do u collect? -> INVENTORY.
    private int inventoryItems = 0;
    public int InventoryItemsCount => inventoryItems;

    private List<PowerUpData> listOfInventoryItems = new List<PowerUpData>();
    public List<PowerUpData> InventoryItems => listOfInventoryItems;

    private bool trapInm;
    private bool _hasStats = false;
    private bool playerBreakBreakeablesOnTouch;
    public bool BreakablesOnTouch => playerBreakBreakeablesOnTouch;
    public bool DisableHealthDrops => disableHealthDrops;
    public bool TrapImmunity => trapInm;
    public float EnemyTrapDamageMultiplier => enemyTrapDamageMultiplier;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        // If attached to UI prefab which has DontDestroyOnLoad, this remains persistent.
    }

    private void Start()
    {
        BindToPlayer();
    }

    public void BindToPlayer()
    {
        playerController = FindFirstObjectByType<Player>();
        if (playerController == null) return;

        healthPlayer = playerController.GetComponent<Health>();
        
        if (healthPlayer != null)
        {
            healthPlayer.OnHealthChanged.RemoveListener(SyncHealth);
        }

        if (!_hasStats)
        {
            // FIRST TIME: Capture defaults from the player prefab instance
            currentSpeed = playerController.speed;
            currentDashSpeed = playerController.dashSpeed;
            currentNormalDamage = playerController.WeaponBaseDamage;
            currentCritChance = playerController.BaseCritChance;

            if (healthPlayer != null)
            {
                currentHealth = healthPlayer.currentHealth;
                maxHealth = healthPlayer.maxHealth;
            }
            _hasStats = true;
            Debug.Log("PlayerStatsManager: Captured initial player stats.");
        }
        else
        {
            playerController.speed = currentSpeed;
            playerController.dashSpeed = currentDashSpeed;
            playerController.WeaponBaseDamage = currentNormalDamage;
            playerController.BaseCritChance = currentCritChance;

            // HP carries over between rooms (GDD). A stored 0 (dead) is never carried into a room.
            if (healthPlayer != null && currentHealth > 0f)
            {
                healthPlayer.RestoreHealth(currentHealth, maxHealth);
            }
            Debug.Log("PlayerStatsManager: Applied persistent stats to new player.");
        }

        if (healthPlayer != null)
        {
            healthPlayer.OnHealthChanged.AddListener(SyncHealth);
        }
        
    }

    private void OnDestroy()
    {
        if (healthPlayer != null)
        {
            healthPlayer.OnHealthChanged.RemoveListener(SyncHealth);
        }
    }

    private void SyncHealth(float current, float max)
    {
        currentHealth = current;
        maxHealth = max;
    }

    public void AddCoins(int amount)
    {
        currentCoins += amount;
        Debug.Log($"Coins collected: {amount}. Total: {currentCoins}");
    }

    public bool CanBuy(int itemValue)
    {
        if(currentCoins >= itemValue)
        {
            return true;
        }
        return false;
    }

    public bool tryToBuy(int itemValue)
    {
        if(currentCoins < itemValue)
        {
            return false;
        }

        currentCoins -= itemValue;
        return true;
    }
    public void Heal(float amount)
    {
        if (healthPlayer != null)
        {
            healthPlayer.currentHealth = Mathf.Min(healthPlayer.currentHealth + amount, healthPlayer.maxHealth);
            Debug.Log($"Healed for {amount}. Current health: {currentHealth}/{maxHealth}");
        }
    }

    public void ApplyPowerUpEffect(PowerUpData pUp)
    {
        if(pUp == null)
        {
            return;
        }
        inventoryItems++; /////
        listOfInventoryItems.Add(pUp);
        
        // NO SWITCH RN-> JUST NOTIFY THE POWERUP CONCRETE CLASSES TO APPLY THEIR EFFECTS..
        PowerUpNotificator.InstanceP.Notify(pUp);
    }

    // INCREASES.
    public void MoreNormalDamage(float v)
    {
        currentNormalDamage += v;
        if (playerController != null)
        {
            playerController.WeaponBaseDamage = currentNormalDamage;
        }
    }

    public void MoreCriticalDamage(float v)
    {
        currentCriticalDamage += v;
    }

    public void MoreSpecialDamage(float v)
    {
        currentSpecialDamage += v;
    }

    public void MoreSpeed(float v)
    {
        currentSpeed += v;
        if (playerController != null)
        {
            playerController.speed = currentSpeed;
        }
    }

    public void MoreSpeedPercentage(float percentage)
    {
        currentSpeed *= 1f + percentage;
        if (playerController != null)
        {
            playerController.speed = currentSpeed;
        }
    }
    public void MoreDashSpeed(float v)
    {
        currentDashSpeed += v;
        if (playerController != null)
        {
            playerController.dashSpeed = currentDashSpeed;
        }
    }

    public void ApplyStun(float v)
    {
        Debug.Log("STUNNED");
        /////
    }

    public void MoreMaxHealth(float v)
    {
        if (healthPlayer != null)
        {

            healthPlayer.maxHealth += v;
            healthPlayer.currentHealth += v;
        }
    }

    public void MoreEnemyLootRate(float value)
    {
        Debug.Log("MORE LOOT!!");
    }

    public void MoreEnemySpawnRate(float value)
    {
        Debug.Log("MORE ENEMIES!!");
    }

    public void MoreHealthDropChance(float value)
    {
        healthDropChanceBonus += value;
    }

    public void DisableHealthDropsForRun(float value)
    {
        if (value > 0f)
        {
            disableHealthDrops = true;
        }
    }
    
    public void SetEnemyCoinsLoot(float amountToAdd, float chanceToMultiply)
    {
        enemyCoinAmountMultiplier =
        Mathf.Max(0f, amountToAdd);

        enemyCoinDropChanceMultiplier =
        Mathf.Clamp01(chanceToMultiply);
    }
    public void SetPlayerBreakBreakeables(bool e)
    {
        playerBreakBreakeablesOnTouch=e;
    }
    
    public void SetTrapInmunity(bool e)
    {
        trapInm= e;
    }

    public void SetEnemyGetMoreTrapsDamage(float m)
    {
        enemyTrapDamageMultiplier =  Mathf.Clamp(m, 0f, 1f);
    }
    
    public void ResetAllThePlayerStats()
    {
        _hasStats = false;
        currentHealth = 0f; // the map shows "-- / --" until the next room's player is captured
        maxHealth = 0f;
        currentCriticalDamage = 25.0f;
        currentSpecialDamage = 20.0f;
        currentAttackSpeed = 1.0f;
        currentCoins = 0;
        healthDropChanceBonus = 0f;
        disableHealthDrops = false;
        Enemy.ResetEnemyCoinLoot();
        
        Enemy.ResetEnemyTicketLoot();
        EnemyKnockback.KnockIntoPits = false;
        EnemyDamageModifier.Reset();
        EnemyHealthModifier.Reset();
        trapInm = false;
        enemyTrapDamageMultiplier = 1f;
        
        playerBreakBreakeablesOnTouch = false;
        inventoryItems = 0;
        enemyCoinAmountMultiplier = 1f;
        enemyCoinDropChanceMultiplier = 1f;
        listOfInventoryItems.Clear();

        // Let go of the old run's player instead of re-capturing it: after a boss win it is still
        // alive and damaged here, and its HP would leak into the next run. The next room's player
        // is captured fresh when it loads (UIManager.OnSceneLoaded -> BindToPlayer).
        if (healthPlayer != null) healthPlayer.OnHealthChanged.RemoveListener(SyncHealth);
        healthPlayer = null;
        playerController = null;
    }
}