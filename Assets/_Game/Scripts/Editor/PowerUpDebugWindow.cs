using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Debug window to switch items (PowerUpData) on and off in Play Mode, without buying them.
/// On applies the item as a purchase would (no coins spent). Off takes it out of the inventory
/// and undoes its effect (PlayerStatsManager.RemovePowerUp). The items stay off the shop while on.
/// </summary>
public class PowerUpDebugWindow : EditorWindow
{
    private readonly List<PowerUpData> _items = new List<PowerUpData>();
    private string _search = "";
    private Vector2 _scroll;

    [MenuItem("Tools/Debug/Items")]
    private static void Open()
    {
        GetWindow<PowerUpDebugWindow>("Items (debug)");
    }

    private void OnEnable() => FindItems();

    private void OnProjectChange() => FindItems();

    // A purchase in the shop changes the inventory too: keep the toggles in step.
    private void OnInspectorUpdate()
    {
        if (EditorApplication.isPlaying) Repaint();
    }

    private void FindItems()
    {
        _items.Clear();
        foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(PowerUpData)))
        {
            PowerUpData item = AssetDatabase.LoadAssetAtPath<PowerUpData>(AssetDatabase.GUIDToAssetPath(guid));
            if (item != null) _items.Add(item);
        }
        _items.Sort((a, b) => string.Compare(DisplayName(a), DisplayName(b), System.StringComparison.OrdinalIgnoreCase));
    }

    private void OnGUI()
    {
        PlayerStatsManager stats = EditorApplication.isPlaying ? PlayerStatsManager.Instance : null;

        if (!EditorApplication.isPlaying)
        {
            EditorGUILayout.HelpBox("Enter Play Mode and walk into a room to switch items on and off.", MessageType.Info);
        }
        else if (stats == null)
        {
            EditorGUILayout.HelpBox("No PlayerStatsManager in the game yet.", MessageType.Warning);
        }
        else if (!stats.CanChangePowerUps)
        {
            EditorGUILayout.HelpBox("Items can only change inside a room (no PowerUpNotificator in this scene).", MessageType.Warning);
        }

        bool canChange = stats != null && stats.CanChangePowerUps;

        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField(stats != null ? $"Owned: {stats.InventoryItemsCount}/{_items.Count}" : $"{_items.Count} items", GUILayout.Width(110));
            using (new EditorGUI.DisabledScope(!canChange))
            {
                if (GUILayout.Button(new GUIContent("All on", "Every item the search shows"))) SetAll(stats, true);
                if (GUILayout.Button(new GUIContent("All off", "Every item the search shows"))) SetAll(stats, false);
            }
        }

        _search = EditorGUILayout.TextField("Search", _search);

        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        using (new EditorGUI.DisabledScope(!canChange))
        {
            foreach (PowerUpData item in _items)
            {
                if (item == null || !Matches(item)) continue;
                DrawItem(stats, item);
            }
        }
        EditorGUILayout.EndScrollView();
    }

    private void DrawItem(PlayerStatsManager stats, PowerUpData item)
    {
        bool owned = stats != null && stats.HasPowerUp(item);

        using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
        {
            bool wanted = EditorGUILayout.ToggleLeft(DisplayName(item), owned, EditorStyles.boldLabel, GUILayout.Width(200));
            EditorGUILayout.LabelField(Effects(item), EditorStyles.miniLabel);
            if (GUILayout.Button("Select", EditorStyles.miniButton, GUILayout.Width(50)))
            {
                Selection.activeObject = item;
                EditorGUIUtility.PingObject(item);
            }

            if (wanted != owned) SetOwned(stats, item, wanted);
        }
    }

    // Only the items the search shows, so a group of items can be switched on in one click.
    private void SetAll(PlayerStatsManager stats, bool on)
    {
        foreach (PowerUpData item in _items)
        {
            if (item != null && Matches(item)) SetOwned(stats, item, on);
        }
    }

    private static void SetOwned(PlayerStatsManager stats, PowerUpData item, bool on)
    {
        if (stats == null || !stats.CanChangePowerUps) return;

        if (on)
        {
            if (stats.HasPowerUp(item)) return;
            stats.ApplyPowerUpEffect(item);
            Debug.Log($"[Items debug] On: {DisplayName(item)}");
        }
        else if (stats.RemovePowerUp(item))
        {
            Debug.Log($"[Items debug] Off: {DisplayName(item)}");
        }
    }

    private bool Matches(PowerUpData item)
    {
        if (string.IsNullOrEmpty(_search)) return true;
        return DisplayName(item).IndexOf(_search, System.StringComparison.OrdinalIgnoreCase) >= 0
            || Effects(item).IndexOf(_search, System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static string DisplayName(PowerUpData item) =>
        string.IsNullOrEmpty(item.powerUpName) ? item.name : item.powerUpName;

    private static string Effects(PowerUpData item)
    {
        if (item.effects == null || item.effects.Length == 0) return "(no effects)";
        var text = new StringBuilder();
        foreach (PowerUpData.PowerUpEffect effect in item.effects)
        {
            if (effect == null) continue;
            if (text.Length > 0) text.Append(", ");
            text.Append(effect.type).Append(' ').Append(effect.value.ToString("0.##"));
        }
        return text.ToString();
    }
}
