using System;
using System.Globalization;
using UnityEditor;
using UnityEngine.UIElements;

/// <summary>Pause, one frame at a time, and the speed of the game. At the top of every debug window.</summary>
public class TimeBar : VisualElement
{
    private readonly Button _pause;
    private readonly ChoiceBar<float> _speeds;

    public TimeBar()
    {
        AddToClassList("time-bar");

        _pause = DebugUi.Button("Pause", () => EditorApplication.isPaused = !EditorApplication.isPaused, "Freeze the entire game");
        Add(_pause);
        Add(DebugUi.Button("Step", EditorApplication.Step, "Advance one frame and stay paused"));

        _speeds = new ChoiceBar<float>(DebugTime.SetSpeed,
            Array.ConvertAll(DebugTime.Speeds, speed => (speed, "x" + speed.ToString("0.##", CultureInfo.InvariantCulture), (string)null)));
        Add(_speeds);

        schedule.Execute(Refresh).Every(100);
        Refresh();
    }

    private void Refresh()
    {
        SetEnabled(EditorApplication.isPlaying);
        _pause.EnableInClassList("on", EditorApplication.isPaused);
        _speeds.Show(DebugTime.Speed);
    }
}
