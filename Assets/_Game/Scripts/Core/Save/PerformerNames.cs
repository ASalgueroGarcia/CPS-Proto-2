using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The performer names a save slot can carry (GDD > Interface > Menus > Save Slots).
/// One name per slot, at most 14 characters; a new slot is offered a random stage name but
/// can reroll or type any other. Blank names fall back to the suggested default.
/// </summary>
public static class PerformerNames
{
    public const int MaxLength = 14;

    private static readonly string[] Defaults =
    {
        "Harlequin",
        "Pierrot",
        "Scaramouche",
        "Pantalone",
        "Columbina",
        "Pulcinella",
        "Brighella",
        "Tartaglia",
    };

    /// <summary>The stage names offered as random defaults.</summary>
    public static IReadOnlyList<string> All => Defaults;

    /// <summary>Trims and shortens a typed name; whitespace or control text becomes empty.</summary>
    public static string Normalize(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;

        string cleaned = raw.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ').Trim();
        if (cleaned.Length > MaxLength) cleaned = cleaned.Substring(0, MaxLength);
        return cleaned.TrimEnd();
    }

    /// <summary>A usable name: the typed one, or the suggested default, or the first stage name.</summary>
    public static string Resolve(string typed, string suggestedDefault)
    {
        string cleaned = Normalize(typed);
        if (cleaned.Length > 0) return cleaned;

        cleaned = Normalize(suggestedDefault);
        return cleaned.Length > 0 ? cleaned : Defaults[0];
    }

    /// <summary>A random default stage name for the naming card.</summary>
    public static string RandomDefault() => Defaults[UnityEngine.Random.Range(0, Defaults.Length)];

    /// <summary>A random default different from the one already shown, so "another name" always changes it.</summary>
    public static string RandomDefaultExcept(string current)
    {
        string currentClean = Normalize(current);
        for (int attempt = 0; attempt < Defaults.Length; attempt++)
        {
            string candidate = RandomDefault();
            if (!string.Equals(candidate, currentClean, StringComparison.OrdinalIgnoreCase)) return candidate;
        }

        return DifferentFrom(current);
    }

    /// <summary>Deterministic default for a slot: legacy saves without a name get the same one every time.</summary>
    public static string DefaultForSlot(int slot)
    {
        int index = ((slot % Defaults.Length) + Defaults.Length) % Defaults.Length;
        return Defaults[index];
    }

    /// <summary>The first default that differs from <paramref name="current"/>.</summary>
    public static string DifferentFrom(string current)
    {
        string currentClean = Normalize(current);
        for (int i = 0; i < Defaults.Length; i++)
        {
            if (!string.Equals(Defaults[i], currentClean, StringComparison.OrdinalIgnoreCase)) return Defaults[i];
        }

        return Defaults[0];
    }
}
