using System;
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

        _pause = DebugUi.Button("Pausa", () => EditorApplication.isPaused = !EditorApplication.isPaused, "Congela el juego entero");
        Add(_pause);
        Add(DebugUi.Button("Paso", EditorApplication.Step, "Avanza un fotograma y se queda en pausa"));

        _speeds = new ChoiceBar<float>(DebugTime.SetSpeed,
            Array.ConvertAll(DebugTime.Speeds, speed => (speed, $"x{speed:0.##}", (string)null)));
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
