using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The three assets with the player's numbers, and how a change in one reaches the running player,
/// who works on copies of them. The stats the items change go through PlayerStatsManager, which
/// moves the base and keeps the items on top.
/// </summary>
public static class PlayerTuning
{
    private const string PlayerPrefab = "Assets/_Game/Prefabs/Player/Player.prefab";

    private static Player _player;
    private static ScriptableObject[] _assets;

    public static Player CurrentPlayer
    {
        get
        {
            if (!EditorApplication.isPlaying) return null;
            if (_player == null) _player = Object.FindFirstObjectByType<Player>();
            return _player;
        }
    }

    /// <summary>PlayerConfig, PlayerData and ScissorsWeaponData, as the player prefab has them.</summary>
    public static IReadOnlyList<ScriptableObject> Assets
    {
        get
        {
            if (_assets == null || System.Array.Exists(_assets, asset => asset == null)) _assets = FindAssets();
            return _assets;
        }
    }

    public static ScissorsWeapon WeaponOf(Player player) =>
        player != null && player.Weapon != null ? player.Weapon.CurrentWeapon as ScissorsWeapon : null;

    public static FieldInfo[] FieldsOf(ScriptableObject asset) =>
        asset.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public);

    /// <summary>Applies one changed field to the running game. <paramref name="before"/> is the value it last had there.</summary>
    public static void Push(ScriptableObject asset, FieldInfo field, object before, object now)
    {
        Player player = CurrentPlayer;
        ScissorsWeapon weapon = WeaponOf(player);

        switch (asset)
        {
            case PlayerConfig _:
                if (field.Name == nameof(PlayerConfig.speed)) PushBase(PlayerBaseStat.Speed, (float)now);
                else if (field.Name == nameof(PlayerConfig.dashSpeed)) PushBase(PlayerBaseStat.DashSpeed, (float)now);
                else if (player != null && player.Config != null) field.SetValue(player.Config, now);
                break;

            case PlayerData _:
                if (player != null && player.Data != null) field.SetValue(player.Data, now);
                if (field.Name == nameof(PlayerData.maxHealth)) PushMaxHealth((float)now - (float)before);
                break;

            case ScissorsWeaponData _:
                if (field.Name == nameof(ScissorsWeaponData.weaponBaseDamage)) PushBase(PlayerBaseStat.NormalDamage, (float)now);
                else if (field.Name == nameof(ScissorsWeaponData.baseCritChance)) PushBase(PlayerBaseStat.CritChance, (float)now);
                else if (weapon != null)
                {
                    field.SetValue(weapon.Data, now);
                    // Starts the combo over, so only for the timings the combo copies.
                    if (field.Name == nameof(ScissorsWeaponData.comboResetTime) || field.Name == nameof(ScissorsWeaponData.attackCooldown))
                        weapon.RefreshTuning();
                }
                break;
        }
    }

    private static void PushBase(PlayerBaseStat stat, float value)
    {
        if (PlayerStatsManager.Instance != null && PlayerStatsManager.Instance.SetBaseStat(stat, value)) return;

        // A scene with a player and no stats manager: no items either.
        Player player = CurrentPlayer;
        if (player == null) return;
        switch (stat)
        {
            case PlayerBaseStat.Speed: player.speed = value; break;
            case PlayerBaseStat.DashSpeed: player.dashSpeed = value; break;
            case PlayerBaseStat.NormalDamage: player.WeaponBaseDamage = value; break;
            case PlayerBaseStat.CritChance: player.BaseCritChance = value; break;
        }
    }

    private static void PushMaxHealth(float change)
    {
        if (PlayerStatsManager.Instance != null && PlayerStatsManager.Instance.ShiftMaxHealth(change)) return;

        Player player = CurrentPlayer;
        if (player == null || player.playerHealth == null) return;
        player.playerHealth.maxHealth = Mathf.Max(1f, player.playerHealth.maxHealth + change);
        if (change > 0f) player.playerHealth.currentHealth += change;
    }

    private static ScriptableObject[] FindAssets()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
        if (prefab == null) return System.Array.Empty<ScriptableObject>();

        var found = new List<ScriptableObject>();
        void Add(Object component, string field)
        {
            if (component == null) return;
            var asset = new SerializedObject(component).FindProperty(field)?.objectReferenceValue as ScriptableObject;
            if (asset != null) found.Add(asset);
        }

        Add(prefab.GetComponent<Player>(), "config");
        Add(prefab.GetComponent<Player>(), "data");
        Add(prefab.GetComponentInChildren<ScissorsWeapon>(true), "_data");
        return found.ToArray();
    }
}
