using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Which numbers of an enemy the window lets you tune, and how the ones that differ from its prefab
/// are copied: to the prefab to keep them, or to a new copy of the enemy.
/// </summary>
public static class EnemyPrefabSaver
{
    // Counters and gizmo colours, not tuning.
    private static readonly HashSet<string> NotTuning = new HashSet<string>
    {
        "totalSoldiersSpawned", "showG", "radiusV", "lastPointGizCol"
    };

    public static MonoBehaviour StrategyOf(Enemy enemy) => enemy.AttackStrategy as MonoBehaviour;

    /// <summary>The asset with the attack's numbers, for the enemies that have one. Shared by all of its kind.</summary>
    public static ScriptableObject SettingsAssetOf(Enemy enemy)
    {
        MonoBehaviour strategy = StrategyOf(enemy);
        if (strategy == null) return null;
        var asset = new SerializedObject(strategy).FindProperty("settings")?.objectReferenceValue as ScriptableObject;
        return asset != null && EditorUtility.IsPersistent(asset) ? asset : null;
    }

    public static bool IsTunable(Enemy enemy, SerializedProperty property)
    {
        // The Caterpillar and Alice write these from their own settings asset.
        if (enemy.AttackStrategy is CaterpillarAttack && property.propertyPath.StartsWith("settings.")) return false;
        if (enemy.AttackStrategy is AliceAttack && property.propertyPath == "settings.maxHealth") return false;
        return property.propertyType != SerializedPropertyType.ObjectReference && !NotTuning.Contains(property.name);
    }

    /// <summary>The tunable numbers of the Enemy component, one property each.</summary>
    public static List<SerializedProperty> EnemyProperties(Enemy enemy)
    {
        var found = new List<SerializedProperty>();
        SerializedProperty property = new SerializedObject(enemy).FindProperty("settings");
        SerializedProperty end = property.GetEndProperty();
        for (bool inside = property.NextVisible(true); inside && !SerializedProperty.EqualContents(property, end); inside = property.NextVisible(false))
        {
            if (IsTunable(enemy, property)) found.Add(property.Copy());
        }
        return found;
    }

    /// <summary>The tunable numbers of its attack component.</summary>
    public static List<SerializedProperty> StrategyProperties(Enemy enemy)
    {
        var found = new List<SerializedProperty>();
        MonoBehaviour strategy = StrategyOf(enemy);
        if (strategy == null) return found;
        foreach (SerializedProperty property in DebugUi.TopLevel(new SerializedObject(strategy)))
        {
            if (IsTunable(enemy, property)) found.Add(property);
        }
        return found;
    }

    /// <summary>How many tunable numbers of an enemy differ from another of its kind.</summary>
    public static int CountChanges(Enemy from, Enemy to) => Copy(from, to, false);

    /// <summary>Copies the tunable numbers that differ, and nothing else. Returns how many.</summary>
    public static int CopyChanges(Enemy from, Enemy to) => Copy(from, to, true);

    /// <summary>Writes the enemy's changed numbers to its prefab, on disk.</summary>
    public static int SaveToPrefab(Enemy enemy, GameObject prefab)
    {
        int changed = CopyChanges(enemy, prefab.GetComponent<Enemy>());
        if (changed > 0) PrefabUtility.SavePrefabAsset(prefab);
        return changed;
    }

    private static int Copy(Enemy from, Enemy to, bool write)
    {
        int changed = CopyAll(EnemyProperties(from), to, write);

        MonoBehaviour strategy = StrategyOf(from);
        // By type: a prefab has not run Awake, so it does not know its strategy yet.
        Component target = strategy != null ? to.GetComponent(strategy.GetType()) : null;
        if (target != null) changed += CopyAll(StrategyProperties(from), target, write);
        return changed;
    }

    private static int CopyAll(List<SerializedProperty> properties, Object target, bool write)
    {
        var destination = new SerializedObject(target);
        int changed = 0;
        foreach (SerializedProperty property in properties)
        {
            SerializedProperty other = destination.FindProperty(property.propertyPath);
            if (other == null || SerializedProperty.DataEquals(property, other)) continue;
            changed++;
            if (write) destination.CopyFromSerializedProperty(property);
        }
        if (write && changed > 0) destination.ApplyModifiedProperties();
        return changed;
    }
}
