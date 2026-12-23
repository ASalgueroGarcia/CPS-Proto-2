using System.Collections.Generic;
using static PowerUpData;

public enum ItemFamily { Attack, Special, Dash, Health, Enemies, Other }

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
                return ItemFamily.Attack;

            case PowerUpType.SpecialDamage:
            case PowerUpType.Stun:
            case PowerUpType.HeavyAttackCooldownMultiplier:
            case PowerUpType.HeavyAttackDamageMultiplier:
            case PowerUpType.HeavyAttackRangeMultiplier:
            case PowerUpType.HeavyAttackAOE:
            case PowerUpType.HeavyAttackExplosion:
                return ItemFamily.Special;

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
                return ItemFamily.Health;

            case PowerUpType.EnemyLoot:
            case PowerUpType.EnemySpawn:
            case PowerUpType.EnemyHealthReduction:
            case PowerUpType.EnemyHealthMultiplier:
            case PowerUpType.EnemyDamage:
            case PowerUpType.EnemyTicketDropLoot:
                return ItemFamily.Enemies;

            default:
                return ItemFamily.Other;
        }
    }

    /// <summary>An item with several effects belongs to the family of each.</summary>
    public static bool Has(PowerUpData item, ItemFamily family)
    {
        if (item.effects == null || item.effects.Length == 0) return family == ItemFamily.Other;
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
        if (item.effects == null || item.effects.Length == 0) return "(no effects)";
        var parts = new List<string>();
        foreach (PowerUpEffect effect in item.effects)
        {
            if (effect != null) parts.Add($"{SplitWords(effect.type.ToString())} {effect.value:0.##}");
        }
        return string.Join(", ", parts);
    }

    // Spaces camelCase enum names so narrow windows can wrap them cleanly on word boundaries.
    private static string SplitWords(string name)
    {
        if (string.IsNullOrEmpty(name)) return string.Empty;
        var result = new System.Text.StringBuilder(name.Length + 6);
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            if (i > 0 && char.IsUpper(c) && (char.IsLower(name[i - 1]) || (i + 1 < name.Length && char.IsLower(name[i + 1]))))
                result.Append(' ');
            result.Append(c);
        }
        return result.ToString();
    }
}
