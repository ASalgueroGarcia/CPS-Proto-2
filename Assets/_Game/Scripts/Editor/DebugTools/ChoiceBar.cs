using System;
using UnityEngine.UIElements;

/// <summary>Buttons where only one is on at a time.</summary>
public class ChoiceBar<T> : VisualElement
{
    private readonly (T value, Button button)[] _options;

    public ChoiceBar(Action<T> onPick, params (T value, string text, string tooltip)[] options)
    {
        AddToClassList("row");
        _options = Array.ConvertAll(options, option =>
        {
            Button button = DebugUi.Button(option.text, () => onPick(option.value), option.tooltip);
            Add(button);
            return (option.value, button);
        });
    }

    public void Show(T current)
    {
        foreach ((T value, Button button) in _options) button.EnableInClassList("on", Equals(value, current));
    }
}
