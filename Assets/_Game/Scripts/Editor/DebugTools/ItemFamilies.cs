using System.Collections.Generic;
using static PowerUpData;

public enum ItemFamily { Ataque, Especial, Dash, Vida, Enemigos, Otros }

/// <summary>Sorts the items by what they change, for the filters of the items window.</summary>
public static class ItemFamilies
{
    public static ItemFamily Of(PowerUpType type)
    {
        switch (type)
        {
            case PowerUpType.NormalDamage:
            case PowerUpType.CriticalDamage:
            case PowerUpType.NormalAttackVelocityAndLessDmg:
            case PowerUpType.NormalAttackCooldownMultiplier:
            case PowerUpType.NormalAttackDamageMultiplier:
            case PowerUpType.NormalAttackComboStep:
            case PowerUpType.CritChanceMultiplier:
            case PowerUpType.KnockbackIntoPits:
            case PowerUpType.ComboDisk:
                return ItemFamily.Ataque;

            case PowerUpType.SpecialDamage:
            case PowerUpType.Stun:
            case PowerUpType.HeavyAttackCooldownMultiplier:
            case PowerUpType.HeavyAttackDamageMultiplier:
            case PowerUpType.HeavyAttackRangeMultiplier:
            case PowerUpType.HeavyAttackAOE:
            case PowerUpType.HeavyAttackExplosion:
                return ItemFamily.Especial;

            case PowerUpType.DashSpeed:
            case PowerUpType.DashDamage:
            case PowerUpType.DashDistance:
            case PowerUpType.DashAOEEffect:
            case PowerUpType.DashCooldown:
                return ItemFamily.Dash;

            case PowerUpType.Health:
            case PowerUpType.PlayerInvincibility:
            case PowerUpType.HealthDropChance:
            case PowerUpType.DisableHealthDrops:
            case PowerUpType.HealOnComboFinisherKill:
            case PowerUpType.HealOnHeavyAttackKill:
                return ItemFamily.Vida;

            case PowerUpType.EnemyLoot:
            case PowerUpType.EnemySpawn:
            case PowerUpType.EnemyHealthReduction:
            case PowerUpType.EnemyHealthMultiplier:
            case PowerUpType.EnemyDamage:
            case PowerUpType.EnemyTicketDropLoot:
                return ItemFamily.Enemigos;

            default:
                return ItemFamily.Otros;
        }
    }

    /// <summary>An item with several effects belongs to the family of each.</summary>
    public static bool Has(PowerUpData item, ItemFamily family)
    {
        if (item.effects == null || item.effects.Length == 0) return family == ItemFamily.Otros;
        foreach (PowerUpEffect effect in item.effects)
        {
            if (effect != null && Of(effect.type) == family) return true;
        }
        return false;
    }

    public static string NameOf(PowerUpData item) =>
        string.IsNullOrEmpty(item.powerUpName) ? item.name : item.powerUpName;

    public static string EffectsOf(PowerUpData item)
    {
        if (item.effects == null || item.effects.Length == 0) return "(sin efectos)";
        var parts = new List<string>();
        foreach (PowerUpEffect effect in item.effects)
        {
            if (effect != null) parts.Add($"{effect.type} {effect.value:0.##}");
        }
        return string.Join(", ", parts);
    }
}
