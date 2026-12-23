using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

/// <summary>Short forms for the elements the debug windows repeat.</summary>
public static class DebugUi
{
    public static Label Text(string text, params string[] classes)
    {
        var label = new Label(text);
        foreach (string name in classes) label.AddToClassList(name);
        return label;
    }

    public static Button Button(string text, Action onClick, string tooltip = null, string style = null)
    {
        var button = new Button(onClick) { text = text, tooltip = tooltip };
        if (style != null) button.AddToClassList(style);
        return button;
    }

    public static VisualElement Row(params VisualElement[] children)
    {
        var row = new VisualElement();
        row.AddToClassList("row");
        foreach (VisualElement child in children) row.Add(child);
        return row;
    }

    public static VisualElement Card(VisualElement parent, string title)
    {
        var card = new VisualElement();
        card.AddToClassList("card");
        card.Add(Text(title, "card-title"));
        parent.Add(card);
        return card;
    }

    public static Toggle Toggle(string text, bool value, Action<bool> onChange, string tooltip = null)
    {
        var toggle = new Toggle { text = text, value = value, tooltip = tooltip };
        toggle.style.marginRight = 12;
        toggle.RegisterValueChangedCallback(change => onChange(change.newValue));
        return toggle;
    }

    /// <summary>The fields of an object as the Inspector shows them, bound to it.</summary>
    public static VisualElement Fields(SerializedObject target)
    {
        var fields = new VisualElement();
        foreach (SerializedProperty property in TopLevel(target)) fields.Add(new PropertyField(property));
        fields.Bind(target);
        return fields;
    }

    /// <summary>The first level of fields the Inspector would show, without the script.</summary>
    public static IEnumerable<SerializedProperty> TopLevel(SerializedObject target)
    {
        SerializedProperty property = target.GetIterator();
        for (bool enter = true; property.NextVisible(enter); enter = false)
        {
            if (property.propertyPath != "m_Script") yield return property.Copy();
        }
    }

    /// <summary>Changes the text only when it differs: these run ten times a second.</summary>
    public static void Set(this Label label, string text)
    {
        if (label.text != text) label.text = text;
    }
}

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
