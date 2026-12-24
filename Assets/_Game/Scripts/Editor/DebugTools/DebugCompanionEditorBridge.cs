using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Connects the runtime <see cref="DebugCompanionServer"/> to the Unity Editor:
/// - Supplies a live in-memory <see cref="DebugCompanionCatalog"/> in Editor Play Mode.
/// - Exposes Tools/Debug/Web Panel (Build Companion) to test the external browser panel in Editor.
/// - Generates <c>Resources/DebugCompanionCatalog.asset</c> only for Development Builds and
///   strips it afterwards (and before Release Builds) so Release Builds carry zero debug assets.
/// </summary>
[InitializeOnLoad]
public sealed class DebugCompanionEditorBridge : IPreprocessBuildWithReport, IPostprocessBuildWithReport
{
    private const string CatalogAssetPath = "Assets/_Game/Resources/" + DebugCompanionCatalog.ResourceName + ".asset";
    private const string MapConfigPath = "Assets/_Game/Data/Map/MapConfig.asset";
    private const string OpenOnPlayKey = "Spectracle.DebugCompanion.OpenOnPlay";

    public int callbackOrder => 0;

    static DebugCompanionEditorBridge()
    {
        DebugCompanionCatalog.EditorLoader = BuildInMemoryCatalog;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    [MenuItem("Tools/Debug/Web Panel (Build Companion)")]
    private static void OpenWebPanel()
    {
        if (EditorApplication.isPlaying)
        {
            StartAndOpen();
            return;
        }

        SessionState.SetBool(OpenOnPlayKey, true);
        RoomJumper.PlayFromMap();
    }

    private static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredPlayMode) return;
        if (!SessionState.GetBool(OpenOnPlayKey, false)) return;
        SessionState.EraseBool(OpenOnPlayKey);
        EditorApplication.delayCall += StartAndOpen;
    }

    private static void StartAndOpen()
    {
        DebugCompanionServer server = DebugCompanionServer.StartServer();
        if (server != null && server.IsRunning) server.OpenPanelAndShowBanner(true);
    }

    // ---- build hooks ------------------------------------------------------------------------

    public void OnPreprocessBuild(BuildReport report)
    {
        bool isDevelopment = (report.summary.options & BuildOptions.Development) != 0;
        if (!isDevelopment)
        {
            RemoveGeneratedCatalog();
            return;
        }

        string dir = Path.GetDirectoryName(CatalogAssetPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

        DebugCompanionCatalog asset = AssetDatabase.LoadAssetAtPath<DebugCompanionCatalog>(CatalogAssetPath);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<DebugCompanionCatalog>();
            AssetDatabase.CreateAsset(asset, CatalogAssetPath);
        }

        Populate(asset);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    public void OnPostprocessBuild(BuildReport report)
    {
        RemoveGeneratedCatalog();
    }

    private static void RemoveGeneratedCatalog()
    {
        if (AssetDatabase.LoadAssetAtPath<DebugCompanionCatalog>(CatalogAssetPath) != null)
            AssetDatabase.DeleteAsset(CatalogAssetPath);
    }

    private static DebugCompanionCatalog BuildInMemoryCatalog()
    {
        var catalog = ScriptableObject.CreateInstance<DebugCompanionCatalog>();
        catalog.hideFlags = HideFlags.HideAndDontSave;
        Populate(catalog);
        return catalog;
    }

    private static void Populate(DebugCompanionCatalog catalog)
    {
        var items = new List<PowerUpData>();
        foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(PowerUpData)))
        {
            var item = AssetDatabase.LoadAssetAtPath<PowerUpData>(AssetDatabase.GUIDToAssetPath(guid));
            if (item != null) items.Add(item);
        }
        catalog.items = items.OrderBy(i => i.name, System.StringComparer.OrdinalIgnoreCase).ToArray();
        catalog.enemyPrefabs = EnemiesWindow.Prefabs().ToArray();
        catalog.mapConfig = AssetDatabase.LoadAssetAtPath<MapConfig>(MapConfigPath);
    }
}
