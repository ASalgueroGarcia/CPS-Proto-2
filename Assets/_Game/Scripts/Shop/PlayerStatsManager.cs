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
    // Speed items stack as x -> x * factor + flat, so changing the base can keep both bonuses.
    private float speedBonusMultiplier = 1f;
    private float speedFlatBonus;
    private float healthDropChanceBonus;
    private float enemyTrapDamageMultiplier = 1f;
    private bool disableHealthDrops;
    public float HealthDropChanceBonus => healthDropChanceBonus;

    // BASE: the stats above before any item, captured with them. Taking an item away goes back
    // to these and re-applies the items still owned (RemovePowerUp).
    private float baseNormalDamage;
    private float baseCriticalDamage;
    private float baseSpecialDamage;
    private float baseCritChance;
    private float baseSpeed;
    private float baseDashSpeed;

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
            CaptureBaseStats();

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
        speedFlatBonus += v;
        if (playerController != null)
        {
            playerController.speed = currentSpeed;
        }
    }

    public void MoreSpeedPercentage(float percentage)
    {
        float factor = 1f + percentage;
        currentSpeed *= factor;
        speedBonusMultiplier *= factor;
        speedFlatBonus *= factor;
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
        speedBonusMultiplier = 1f;
        speedFlatBonus = 0f;
        ResetItemModifiers();
        inventoryItems = 0;
        listOfInventoryItems.Clear();

        // Let go of the old run's player instead of re-capturing it: after a boss win it is still
        // alive and damaged here, and its HP would leak into the next run. The next room's player
        // is captured fresh when it loads (UIManager.OnSceneLoaded -> BindToPlayer).
        if (healthPlayer != null) healthPlayer.OnHealthChanged.RemoveListener(SyncHealth);
        healthPlayer = null;
        playerController = null;
    }

    // What the items change outside the player's own stats: drops, traps and the enemies.
    private void ResetItemModifiers()
    {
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
        enemyCoinAmountMultiplier = 1f;
        enemyCoinDropChanceMultiplier = 1f;
    }

    private void CaptureBaseStats()
    {
        baseNormalDamage = currentNormalDamage;
        baseCriticalDamage = currentCriticalDamage;
        baseSpecialDamage = currentSpecialDamage;
        baseCritChance = currentCritChance;
        baseSpeed = currentSpeed;
        baseDashSpeed = currentDashSpeed;
        speedBonusMultiplier = 1f;
        speedFlatBonus = 0f;
    }

    // TUNING IN PLAY MODE (Tools/Debug/Player): the assets are edited, the run keeps its items.

    public float GetBaseStat(PlayerBaseStat stat)
    {
        switch (stat)
        {
            case PlayerBaseStat.Speed: return baseSpeed;
            case PlayerBaseStat.DashSpeed: return baseDashSpeed;
            case PlayerBaseStat.NormalDamage: return baseNormalDamage;
            default: return baseCritChance;
        }
    }

    /// <summary>
    /// Moves a base stat and keeps what the run added on top. Works between rooms too: the next
    /// player gets it. False when no player was captured yet, so there is no base to move.
    /// </summary>
    public bool SetBaseStat(PlayerBaseStat stat, float value)
    {
        if (!_hasStats) return false;

        switch (stat)
        {
            case PlayerBaseStat.Speed:
                baseSpeed = value;
                currentSpeed = baseSpeed * speedBonusMultiplier + speedFlatBonus;
                if (playerController != null) playerController.speed = currentSpeed;
                break;
            case PlayerBaseStat.DashSpeed:
                currentDashSpeed += value - baseDashSpeed;
                baseDashSpeed = value;
                if (playerController != null) playerController.dashSpeed = currentDashSpeed;
                break;
            case PlayerBaseStat.NormalDamage:
                currentNormalDamage += value - baseNormalDamage;
                baseNormalDamage = value;
                if (playerController != null) playerController.WeaponBaseDamage = currentNormalDamage;
                break;
            case PlayerBaseStat.CritChance:
                currentCritChance += value - baseCritChance;
                baseCritChance = value;
                if (playerController != null) playerController.BaseCritChance = currentCritChance;
                break;
        }
        return true;
    }

    /// <summary>Moves the max HP by an amount, with or without a player alive. New HP comes filled; HP taken away never kills.</summary>
    public bool ShiftMaxHealth(float amount)
    {
        if (!_hasStats) return false;

        float max = Mathf.Max(1f, maxHealth + amount);
        float current = Mathf.Clamp(currentHealth + Mathf.Max(0f, amount), 1f, max);
        if (healthPlayer != null)
        {
            healthPlayer.maxHealth = max;
            healthPlayer.currentHealth = current;
        }
        else
        {
            maxHealth = max;
            currentHealth = current;
        }
        return true;
    }

    // DEBUG / TAKING ITEMS AWAY.
    // The effects stack and none of them can be undone one by one, so taking an item away puts
    // every stat back to its base and re-applies the items still owned. HP and coins are kept.

    public bool HasPowerUp(PowerUpData pUp) => pUp != null && listOfInventoryItems.Contains(pUp);

    /// <summary>
    /// Items can only change in a room: the effects listen there (PowerUpNotificator), and the
    /// items left after one is taken away could not be re-applied anywhere else.
    /// </summary>
    public bool CanChangePowerUps => PowerUpNotificator.InstanceP != null;

    /// <summary>Takes every copy of <paramref name="pUp"/> out of the inventory and undoes its effect. False if it wasn't owned or no room is loaded.</summary>
    public bool RemovePowerUp(PowerUpData pUp)
    {
        if (!HasPowerUp(pUp) || !CanChangePowerUps) return false;
        // Every copy: a shop offer drawn before the item was switched on can still sell it again.
        listOfInventoryItems.RemoveAll(item => item == pUp);
        inventoryItems = listOfInventoryItems.Count;
        ReapplyPowerUps();
        return true;
    }

    private void ReapplyPowerUps()
    {
        if (_hasStats)
        {
            currentNormalDamage = baseNormalDamage;
            currentCriticalDamage = baseCriticalDamage;
            currentSpecialDamage = baseSpecialDamage;
            currentCritChance = baseCritChance;
            currentSpeed = baseSpeed;
            speedBonusMultiplier = 1f;
            speedFlatBonus = 0f;
            currentDashSpeed = baseDashSpeed;
        }
        if (playerController != null)
        {
            playerController.speed = currentSpeed;
            playerController.dashSpeed = currentDashSpeed;
            playerController.WeaponBaseDamage = currentNormalDamage;
            playerController.BaseCritChance = currentCritChance;
            playerController.ResetHitInvulnerabilityMultiplier();
            if (playerController.Dash != null) playerController.Dash.ResetPowerUpModifiers();
        }
        ResetItemModifiers();

        PowerUpNotificator.InstanceP.Replay(listOfInventoryItems);
    }
}