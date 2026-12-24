using UnityEditor;
using UnityEngine;

/// <summary>
/// The speed picked in the debug windows. The game sets the time scale to 0 to pause and back to 1
/// (shop, pause menu, room changes), so the picked speed is put back whenever it finds a 1.
/// </summary>
[InitializeOnLoad]
public static class DebugTime
{
    public static readonly float[] Speeds = { 0.1f, 0.25f, 0.5f, 1f, 2f };

    // SessionState: a recompile in Play Mode must not lose the speed.
    private const string SpeedKey = "Spectracle.DebugTime.Speed";

    public static float Speed => SessionState.GetFloat(SpeedKey, 1f);

    static DebugTime()
    {
        EditorApplication.update += KeepSpeed;
        EditorApplication.playModeStateChanged += change =>
        {
            if (change == PlayModeStateChange.ExitingPlayMode) SessionState.SetFloat(SpeedKey, 1f);
        };
    }

    public static void SetSpeed(float speed)
    {
        // Back to 1 first: Resolve only replaces a 1, and a paused game (0) has to stay paused.
        if (Mathf.Approximately(Time.timeScale, Speed)) Time.timeScale = 1f;
        SessionState.SetFloat(SpeedKey, speed);
        KeepSpeed();
    }

    /// <summary>What the time scale should be now. A pause (0) and any other value the game sets are left alone.</summary>
    public static float Resolve(float picked, float current) => Mathf.Approximately(current, 1f) ? picked : current;

    private static void KeepSpeed()
    {
        if (!EditorApplication.isPlaying) return;
        float wanted = Resolve(Speed, Time.timeScale);
        if (!Mathf.Approximately(wanted, Time.timeScale)) Time.timeScale = wanted;
    }
}
