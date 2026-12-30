using System;
using UnityEngine;

/// <summary>
/// Runtime list of items, enemy prefabs and map config for the Development Build web companion.
/// Generated into Resources only during Development Builds (stripped from Release Builds);
/// in the Editor, <see cref="EditorLoader"/> populates it dynamically from AssetDatabase.
/// </summary>
public class DebugCompanionCatalog : ScriptableObject
{
    public const string ResourceName = "DebugCompanionCatalog";

    public PowerUpData[] items = Array.Empty<PowerUpData>();
    public GameObject[] enemyPrefabs = Array.Empty<GameObject>();
    public MapConfig mapConfig;

    /// <summary>Injected by the Editor bridge so Play Mode needs no generated asset on disk.</summary>
    public static Func<DebugCompanionCatalog> EditorLoader { get; set; }

    public static DebugCompanionCatalog Load()
    {
        if (EditorLoader != null)
        {
            DebugCompanionCatalog loaded = EditorLoader();
            if (loaded != null) return loaded;
        }
        return Resources.Load<DebugCompanionCatalog>(ResourceName);
    }
}
