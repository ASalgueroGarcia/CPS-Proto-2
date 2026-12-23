using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// In Play Mode, every edit to the player's assets reaches the running player at once, from the
/// player window or from the normal Inspector. Compares the assets with the last values it saw and
/// applies only the fields that changed. Also keeps how the assets were when Play started, to undo.
/// </summary>
[InitializeOnLoad]
public static class PlayerTuningSync
{
    private const string EnabledKey = "Spectracle.PlayerTuningSync.Enabled";
    private const string SnapshotKey = "Spectracle.PlayerTuningSync.Snapshot.";
    private const double Interval = 0.1;

    private static readonly Dictionary<FieldInfo, object> _seen = new Dictionary<FieldInfo, object>();
    private static double _nextCheck;

    /// <summary>Off, the edits wait: they apply together when it is turned on again.</summary>
    public static bool Enabled
    {
        get => EditorPrefs.GetBool(EnabledKey, true);
        set => EditorPrefs.SetBool(EnabledKey, value);
    }

    static PlayerTuningSync()
    {
        // For a recompile in Play Mode. A normal start remembers them again on entering it.
        EditorApplication.delayCall += Remember;
        EditorApplication.update += Update;
        EditorApplication.playModeStateChanged += change =>
        {
            if (change == PlayModeStateChange.ExitingEditMode) TakeSnapshot();
            if (change == PlayModeStateChange.EnteredPlayMode) Remember();
        };
    }

    /// <summary>Takes the current asset values as the ones the game already has.</summary>
    public static void Remember()
    {
        _seen.Clear();
        foreach (ScriptableObject asset in PlayerTuning.Assets)
        {
            foreach (FieldInfo field in PlayerTuning.FieldsOf(asset)) _seen[field] = field.GetValue(asset);
        }
    }

    /// <summary>Applies the fields that changed since the last call. Returns how many.</summary>
    public static int ApplyChanges()
    {
        int applied = 0;
        foreach (ScriptableObject asset in PlayerTuning.Assets)
        {
            foreach (FieldInfo field in PlayerTuning.FieldsOf(asset))
            {
                object now = field.GetValue(asset);
                if (!_seen.TryGetValue(field, out object before) || Equals(before, now)) continue;
                _seen[field] = now;
                PlayerTuning.Push(asset, field, before, now);
                applied++;
            }
        }
        return applied;
    }

    private static void Update()
    {
        if (!EditorApplication.isPlaying || !Enabled || EditorApplication.timeSinceStartup < _nextCheck) return;
        _nextCheck = EditorApplication.timeSinceStartup + Interval;
        ApplyChanges();
    }

    // ---- undo -------------------------------------------------------------------------------

    public static void TakeSnapshot()
    {
        foreach (ScriptableObject asset in PlayerTuning.Assets)
            SessionState.SetString(SnapshotKey + asset.name, EditorJsonUtility.ToJson(asset));
    }

    public static bool ChangedSinceSnapshot(ScriptableObject asset)
    {
        string snapshot = SessionState.GetString(SnapshotKey + asset.name, string.Empty);
        return snapshot.Length > 0 && snapshot != EditorJsonUtility.ToJson(asset);
    }

    /// <summary>Puts an asset back to how it was when Play Mode last started. A running player follows.</summary>
    public static void Restore(ScriptableObject asset)
    {
        if (!ChangedSinceSnapshot(asset)) return;
        Undo.RecordObject(asset, "Undo player tuning");
        EditorJsonUtility.FromJsonOverwrite(SessionState.GetString(SnapshotKey + asset.name, string.Empty), asset);
        EditorUtility.SetDirty(asset);
    }
}
