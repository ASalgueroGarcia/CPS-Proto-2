using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>The numbers of one enemy, edited live, with a button to keep them in its prefab.</summary>
public class EnemyTuningPanel : VisualElement
{
    private readonly Action<Enemy> _respawn;
    private Enemy _enemy;
    private GameObject _prefab;
    private ScriptableObject _asset;
    private Button _save;
    private Button _saveAsset;

    /// <param name="respawn">Makes the enemy again, for the numbers it only reads when it appears.</param>
    public EnemyTuningPanel(Action<Enemy> respawn)
    {
        _respawn = respawn;
    }

    public void Show(Enemy enemy, GameObject prefab)
    {
        if (_enemy == enemy && _prefab == prefab && childCount > 0) return;
        _enemy = enemy;
        _prefab = prefab;
        _asset = null;
        _save = _saveAsset = null;
        Clear();

        if (enemy == null)
        {
            Add(DebugUi.Text("Select an enemy from the list to view its numbers.", "muted"));
            return;
        }

        _save = DebugUi.Button("Save to prefab", () => EnemyPrefabSaver.SaveToPrefab(_enemy, _prefab),
            "Writes only the modified fields", "primary");
        Button respawn = DebugUi.Button("Respawn", () => _respawn(_enemy),
            "Respawns the enemy with these values (needed for spawn-only settings)");
        respawn.SetEnabled(EnemyDebugGroup.IsTestEnemy(enemy) && prefab != null);
        Add(DebugUi.Row(_save, respawn));

        AddFields("Enemy", EnemyPrefabSaver.EnemyProperties(enemy), Retune);
        AddFields("Attack", EnemyPrefabSaver.StrategyProperties(enemy), null);

        _asset = EnemyPrefabSaver.SettingsAssetOf(enemy);
        if (_asset == null) return;
        ScriptableObject asset = _asset;
        Add(DebugUi.Text(asset.name, "card-title"));
        Add(DebugUi.Text("Shared asset: affects all enemies of this type and persists after exiting Play Mode.", "muted"));
        _saveAsset = DebugUi.Button("Save asset", () => AssetDatabase.SaveAssetIfDirty(asset), null, "primary");
        Add(DebugUi.Row(_saveAsset));
        Add(DebugUi.Fields(new SerializedObject(asset)));
    }

    public void Refresh()
    {
        if (_enemy == null || _save == null) return;

        int changed = _prefab != null ? EnemyPrefabSaver.CountChanges(_enemy, _prefab.GetComponent<Enemy>()) : 0;
        _save.SetEnabled(changed > 0);
        _save.text = changed > 0 ? $"Save to prefab ({changed})" : "Save to prefab";
        if (_saveAsset != null) _saveAsset.SetEnabled(EditorUtility.IsDirty(_asset));
    }

    private void Retune()
    {
        if (_enemy != null) _enemy.Retune();
    }

    private void AddFields(string title, List<SerializedProperty> properties, Action onChange)
    {
        if (properties.Count == 0) return;
        var fields = new VisualElement();
        fields.Add(DebugUi.Text(title, "card-title"));
        foreach (SerializedProperty property in properties)
        {
            fields.Add(new PropertyField(property));
            if (onChange != null) fields.TrackPropertyValue(property, _ => onChange());
        }
        fields.Bind(properties[0].serializedObject);
        Add(fields);
    }
}
