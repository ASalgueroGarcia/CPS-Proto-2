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
            Add(DebugUi.Text("Elige un enemigo de la lista para ver sus números.", "muted"));
            return;
        }

        _save = DebugUi.Button("Guardar en el prefab", () => EnemyPrefabSaver.SaveToPrefab(_enemy, _prefab),
            "Solo escribe los números que has cambiado", "primary");
        Button respawn = DebugUi.Button("Recrear", () => _respawn(_enemy),
            "Lo crea otra vez con estos números. Hace falta para los que solo se leen al aparecer");
        respawn.SetEnabled(EnemyDebugGroup.IsTestEnemy(enemy) && prefab != null);
        Add(DebugUi.Row(_save, respawn));

        AddFields("Enemigo", EnemyPrefabSaver.EnemyProperties(enemy), Retune);
        AddFields("Ataque", EnemyPrefabSaver.StrategyProperties(enemy), null);

        _asset = EnemyPrefabSaver.SettingsAssetOf(enemy);
        if (_asset == null) return;
        ScriptableObject asset = _asset;
        Add(DebugUi.Text(asset.name, "card-title"));
        Add(DebugUi.Text("Es un asset compartido: cambia a todos los de su tipo, también al salir de Play.", "muted"));
        _saveAsset = DebugUi.Button("Guardar asset", () => AssetDatabase.SaveAssetIfDirty(asset), null, "primary");
        Add(DebugUi.Row(_saveAsset));
        Add(DebugUi.Fields(new SerializedObject(asset)));
    }

    public void Refresh()
    {
        if (_enemy == null || _save == null) return;

        int changed = _prefab != null ? EnemyPrefabSaver.CountChanges(_enemy, _prefab.GetComponent<Enemy>()) : 0;
        _save.SetEnabled(changed > 0);
        _save.text = changed > 0 ? $"Guardar en el prefab ({changed})" : "Guardar en el prefab";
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
