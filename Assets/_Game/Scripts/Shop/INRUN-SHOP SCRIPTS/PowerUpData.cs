// SCRIPTABLE OBJECT FOR THE POWERUPS.
using UnityEngine;

[CreateAssetMenu(fileName = "PowerUp_", menuName = "PowerUp/Create new PowerUp")]
public class PowerUpData : ScriptableObject
{
    // VARS
    public string powerUpName;
    public string powerUpDescription;
    public Sprite powerUpIcon;
    public int price;
    [System.Serializable]

    // EFFECT.
    public class PowerUpEffect
    {
        public PowerUpType type;
        public float value;
    }
    
    public enum PowerUpType // IDs -> the order does not change.
    {
        // NORMAL ATTACK
        NormalDamage = 0,
        CriticalDamage = 1,
        SpecialDamage = 2,
        NormalAttackVelocityAndLessDmg = 6,
        NormalAttackCooldownMultiplier = 26,
        NormalAttackDamageMultiplier = 27,
        NormalAttackComboStep= 30,
        CritChanceMultiplier = 31,
        KnockbackIntoPits = 36, // knocked-back enemies can fall into pits (it used to unlock the knockback itself)

        // SPEED & MOVEMENT
        NormalSpeed = 3,
        DashSpeed = 4,
        NormalSpeedPercentage = 20,

        // COMBAT / HEAVY ATTACK
        Stun = 5,
        HeavyAttackCooldownMultiplier = 7,
        HeavyAttackDamageMultiplier = 28,
        HeavyAttackRangeMultiplier = 29,
        HeavyAttackAOE = 8,
        ComboDisk = 34,
        HeavyAttackExplosion = 35,

        // HEALTH
        Health = 9,
        PlayerInvincibility = 33,

        // ENEMIES
        EnemyLoot = 10,
        EnemySpawn = 11,
        EnemyHealthReduction = 12,
        EnemyHealthMultiplier = 13,
        EnemyDamage = 14,
        EnemyTicketDropLoot = 15,

        // HEALTH DROP TRADE-OFFS
        HealthDropChance = 16,
        DisableHealthDrops = 17,
        HealOnComboFinisherKill = 18,
        HealOnHeavyAttackKill = 19,

        // DASH EFFECTS
        DashDamage = 21,
        DashDistance = 22,
        DashAOEEffect = 23,
        DashCooldown = 32,

        // TRAPS
        BreakablesBreakOnTouch = 24,
        TrapProtection = 25
    }

    public PowerUpEffect[] effects;
    public enum ItemRarity{
        Common, Uncommon, Rare
    }
    public enum ItemKindOf{
        InRun, Permanent, Boss, Weapons
    }
}
