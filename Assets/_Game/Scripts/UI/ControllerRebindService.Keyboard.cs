using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>One rebindable keyboard/mouse control: an action, or one direction of Move.</summary>
public readonly struct KeyboardSlot
{
    public readonly string Id;
    public readonly string Label;
    public readonly string ActionName;
    /// <summary>Composite part ("up", "left"...) for movement; empty for a button action.</summary>
    public readonly string Part;

    public KeyboardSlot(string id, string label, string actionName, string part = "")
    {
        Id = id;
        Label = label;
        ActionName = actionName;
        Part = part;
    }
}

public partial class ControllerRebindService
{
    // A new slot also goes in the row order in KeybindsPanel.Keyboard.cs, or it gets no row.
    public static readonly IReadOnlyList<KeyboardSlot> KeyboardSlots = new[]
    {
        new KeyboardSlot("MoveUp", "Move Up", "Move", "up"),
        new KeyboardSlot("MoveDown", "Move Down", "Move", "down"),
        new KeyboardSlot("MoveLeft", "Move Left", "Move", "left"),
        new KeyboardSlot("MoveRight", "Move Right", "Move", "right"),
        new KeyboardSlot("Attack", "Normal Attack", "Attack"),
        new KeyboardSlot("Special", "Special Attack", "Special"),
        new KeyboardSlot("Dash", "Dash", "Dash"),
        new KeyboardSlot("Interact", "Interact", "Interact"),
        new KeyboardSlot("Pause", "Pause", "PAUSE"),
    };

    [Serializable]
    private struct KeyOverride
    {
        public string action;
        public int binding;
        public string path;
    }

    [Serializable]
    private class KeyOverrides
    {
        public List<KeyOverride> list = new List<KeyOverride>();
    }

    public string GetKeyboardPath(string slotId)
    {
        return TryFindSlotBinding(slotId, out InputAction action, out int index)
            ? action.bindings[index].effectivePath
            : string.Empty;
    }

    /// <summary>Puts a slot on a key or mouse button; whatever used it takes the old one.</summary>
    public bool ApplyKeyboardOverride(string slotId, string path, bool persistToSettings = true)
    {
        if (string.IsNullOrWhiteSpace(path) || !TryFindSlotBinding(slotId, out InputAction action, out int index))
            return false;

        CancelInteractiveRebind();
        string previous = action.bindings[index].effectivePath;
        action.ApplyBindingOverride(index, path.Trim());
        SwapKeys(action, index, path.Trim(), previous);
        FinishKeyboardChange(persistToSettings);
        return true;
    }

    /// <summary>Waits for the next key or mouse button and puts the slot on it. Esc cancels.</summary>
    public bool StartInteractiveKeyboardRebind(string slotId, Action onCompleted = null, Action onCanceled = null)
    {
        if (!TryFindSlotBinding(slotId, out InputAction action, out int index))
            return false;

        CancelInteractiveRebind();
        string previous = action.bindings[index].effectivePath;
        bool wasEnabled = action.enabled;
        if (wasEnabled)
            action.Disable();

        var operation = action.PerformInteractiveRebinding(index)
            .WithControlsHavingToMatchPath("<Keyboard>")
            .WithControlsHavingToMatchPath("<Mouse>")
            .WithControlsExcluding("<Keyboard>/anyKey")
            .WithControlsExcluding("<Mouse>/position")
            .WithControlsExcluding("<Mouse>/delta")
            .WithControlsExcluding("<Mouse>/scroll")
            .WithCancelingThrough("<Keyboard>/escape")
            .OnMatchWaitForAnother(0.1f);

        operation.OnComplete(op =>
        {
            string bound = action.bindings[index].effectivePath;
            op.Dispose();
            rebindingOperation = null;
            if (wasEnabled)
                action.Enable();

            SwapKeys(action, index, bound, previous);
            FinishKeyboardChange(true);
            onCompleted?.Invoke();
        });
        operation.OnCancel(op =>
        {
            op.Dispose();
            rebindingOperation = null;
            if (wasEnabled)
                action.Enable();
            onCanceled?.Invoke();
        });

        rebindingOperation = operation;
        operation.Start();
        return true;
    }

    public void ResetKeyboardBindings(bool persistToSettings = true)
    {
        if (actionAsset == null)
            return;

        CancelInteractiveRebind();
        ClearKeyboardOverrides();
        FinishKeyboardChange(persistToSettings);
    }

    private void FinishKeyboardChange(bool persist)
    {
        if (persist)
            settingsService?.SetKeyboardOverrides(SaveKeyboardOverrides());
        BindingsChanged?.Invoke(ActivePresetId);
    }

    private void SwapKeys(InputAction rebound, int reboundIndex, string newPath, string previousPath)
    {
        if (string.IsNullOrEmpty(previousPath))
            return;

        foreach (KeyboardSlot slot in KeyboardSlots)
        {
            InputAction action = FindAction(actionAsset, slot.ActionName);
            if (action == null)
                continue;

            // Every key of the slot, secondary ones too (Dash is on Space and on Shift).
            for (int i = 0; i < action.bindings.Count; i++)
            {
                InputBinding binding = action.bindings[i];
                if ((action == rebound && i == reboundIndex) || !BelongsTo(binding, slot))
                    continue;

                if (string.Equals(binding.effectivePath, newPath, StringComparison.OrdinalIgnoreCase))
                    action.ApplyBindingOverride(i, previousPath);
            }
        }
    }

    private static bool BelongsTo(InputBinding binding, KeyboardSlot slot)
    {
        if (binding.isComposite || IsGamepadBinding(binding))
            return false;

        bool keyboardOrMouse = binding.path != null
                               && (binding.path.StartsWith("<Keyboard>", StringComparison.OrdinalIgnoreCase)
                                   || binding.path.StartsWith("<Mouse>", StringComparison.OrdinalIgnoreCase));
        if (!keyboardOrMouse)
            return false;

        return slot.Part.Length == 0
            ? !binding.isPartOfComposite
            : binding.isPartOfComposite && string.Equals(binding.name, slot.Part, StringComparison.OrdinalIgnoreCase);
    }

    private bool TryFindSlotBinding(string slotId, out InputAction action, out int index)
    {
        foreach (KeyboardSlot slot in KeyboardSlots)
        {
            if (slot.Id != slotId)
                continue;

            action = FindAction(actionAsset, slot.ActionName);
            for (int i = 0; action != null && i < action.bindings.Count; i++)
            {
                if (BelongsTo(action.bindings[i], slot))
                {
                    index = i;
                    return true;
                }
            }
        }

        action = null;
        index = -1;
        return false;
    }

    private IEnumerable<(InputAction action, int index)> KeyboardBindings()
    {
        var seen = new HashSet<(InputAction, int)>();
        foreach (KeyboardSlot slot in KeyboardSlots)
        {
            InputAction action = FindAction(actionAsset, slot.ActionName);
            for (int i = 0; action != null && i < action.bindings.Count; i++)
            {
                if (BelongsTo(action.bindings[i], slot) && seen.Add((action, i)))
                    yield return (action, i);
            }
        }
    }

    private void ClearKeyboardOverrides()
    {
        foreach (var (action, index) in KeyboardBindings())
            action.RemoveBindingOverride(index);
    }

    private string SaveKeyboardOverrides()
    {
        var saved = new KeyOverrides();
        foreach (var (action, index) in KeyboardBindings())
        {
            string path = action.bindings[index].overridePath;
            if (!string.IsNullOrEmpty(path) && path != action.bindings[index].path)
                saved.list.Add(new KeyOverride { action = action.name, binding = index, path = path });
        }

        return saved.list.Count > 0 ? JsonUtility.ToJson(saved) : string.Empty;
    }

    private void ApplyKeyboardFromJson(string json)
    {
        ClearKeyboardOverrides();
        if (string.IsNullOrWhiteSpace(json))
            return;

        KeyOverrides saved;
        try
        {
            saved = JsonUtility.FromJson<KeyOverrides>(json);
        }
        catch (ArgumentException e)
        {
            Debug.LogWarning($"[ControllerRebindService] Invalid keyboardOverridesJson, keeping default keys: {e.Message}");
            return;
        }

        foreach (KeyOverride entry in saved.list)
        {
            InputAction action = FindAction(actionAsset, entry.action);
            if (action != null && entry.binding >= 0 && entry.binding < action.bindings.Count)
                action.ApplyBindingOverride(entry.binding, entry.path);
        }
    }
}
