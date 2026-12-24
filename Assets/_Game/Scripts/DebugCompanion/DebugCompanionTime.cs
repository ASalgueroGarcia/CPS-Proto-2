#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;

/// <summary>
/// Runtime time-scale controller for the build companion: pause, single-frame step, and speed
/// presets that come back after a game menu unpauses Time.timeScale to 1.
/// </summary>
public sealed class DebugCompanionTime
{
    public static readonly float[] Speeds = { 0.1f, 0.25f, 0.5f, 1f, 2f };

    private int _stepUpdatesRemaining;

    public bool Paused { get; private set; }
    public float Speed { get; private set; } = 1f;

    public void SetPaused(bool paused)
    {
        _stepUpdatesRemaining = 0;
        Paused = paused;
        Time.timeScale = paused ? 0f : Speed;
    }

    public void SetSpeed(float speed)
    {
        float clamped = Mathf.Clamp(speed, 0.05f, 4f);
        if (!Paused && Mathf.Approximately(Time.timeScale, Speed)) Time.timeScale = 1f;
        Speed = clamped;
        if (!Paused) Tick();
    }

    /// <summary>Lets one gameplay frame execute at 1x, then pauses again.</summary>
    public void StepFrame()
    {
        Paused = true;
        // 2 updates: this update leaves timeScale at 1 so the frame simulates, the next update freezes it.
        _stepUpdatesRemaining = 2;
        Time.timeScale = 1f;
    }

    public void Reset()
    {
        _stepUpdatesRemaining = 0;
        Paused = false;
        Speed = 1f;
        Time.timeScale = 1f;
    }

    public void Tick()
    {
        if (_stepUpdatesRemaining > 0)
        {
            _stepUpdatesRemaining--;
            if (_stepUpdatesRemaining == 0) Time.timeScale = 0f;
            return;
        }

        if (Paused)
        {
            if (!Mathf.Approximately(Time.timeScale, 0f)) Time.timeScale = 0f;
            return;
        }

        float wanted = Resolve(Speed, Time.timeScale);
        if (!Mathf.Approximately(wanted, Time.timeScale)) Time.timeScale = wanted;
    }

    /// <summary>Replaces 1 (unpaused default) with the picked speed; leaves 0 (pause) and custom slow-mo alone.</summary>
    public static float Resolve(float picked, float current) => Mathf.Approximately(current, 1f) ? picked : current;
}
#endif
