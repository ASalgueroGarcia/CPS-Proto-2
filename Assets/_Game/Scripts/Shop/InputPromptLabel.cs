using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.Utilities;

/// <summary>
/// Shows a button prompt for the device the player used last (GDD, HUD states: "auto-swap to last
/// used device"). The text set in the prefab is the keyboard / mouse prompt. Gamepad prompts follow
/// the active binding (classic / action preset) and use glyphs the HUD fonts can render.
/// </summary>
public class InputPromptLabel : MonoBehaviour
{
    private const string DefaultFallbackPath = "<Gamepad>/buttonNorth";

    private static bool _usingGamepad;
    public static bool UsingGamepad => _usingGamepad;
    private TMP_Text _text;
    private string _keyboardPrompt;
    private string _actionName;
    private string _fallbackPath = DefaultFallbackPath;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void TrackLastDevice()
    {
        InputSystem.onAnyButtonPress.Call(control => _usingGamepad = control.device is Gamepad);
    }

    /// <summary>Adds the swap to the text under <paramref name="prompt"/>.</summary>
    /// <param name="prompt">Object holding the prompt text.</param>
    /// <param name="actionName">Input action whose active gamepad binding the prompt shows.</param>
    /// <param name="fallbackPath">Gamepad control shown when the action or its binding is missing.</param>
    public static void AddTo(GameObject prompt, string actionName = null, string fallbackPath = DefaultFallbackPath)
    {
        if (prompt == null) return;
        TMP_Text text = prompt.GetComponentInChildren<TMP_Text>(true);
        if (text == null || text.TryGetComponent(out InputPromptLabel _)) return;

        InputPromptLabel label = text.gameObject.AddComponent<InputPromptLabel>();
        label._actionName = actionName;
        label._fallbackPath = string.IsNullOrWhiteSpace(fallbackPath) ? DefaultFallbackPath : fallbackPath;
    }

    private void Awake()
    {
        _text = GetComponent<TMP_Text>();
        _keyboardPrompt = _text.text;
    }

    private void Update()
    {
        // A stick has no press to catch, and walking up to a prompt usually means only the stick moved.
        Gamepad gamepad = Gamepad.current;
        if (gamepad != null && gamepad.leftStick.ReadValue().sqrMagnitude > 0.25f) _usingGamepad = true;

        string prompt = _usingGamepad ? GamepadPrompt(gamepad) : _keyboardPrompt;
        if (_text.text != prompt) _text.text = prompt;
    }

    private string GamepadPrompt(Gamepad gamepad)
    {
        string path = ResolveGamepadPath(InputSystem.actions, _actionName, _fallbackPath);
        return FormatGlyph(path, IsPlayStation(gamepad));
    }

    /// <summary>Active gamepad binding of an action, or <paramref name="fallbackPath"/> when it has none.</summary>
    public static string ResolveGamepadPath(InputActionAsset actions, string actionName, string fallbackPath)
    {
        if (actions == null || string.IsNullOrWhiteSpace(actionName))
            return fallbackPath;

        string trimmed = actionName.Trim();
        InputAction action = actions.FindAction(trimmed, false);
        if (action == null)
        {
            foreach (InputActionMap map in actions.actionMaps)
            {
                foreach (InputAction candidate in map.actions)
                {
                    if (string.Equals(candidate.name, trimmed, StringComparison.OrdinalIgnoreCase))
                    {
                        action = candidate;
                        break;
                    }
                }
                if (action != null) break;
            }
        }
        if (action == null) return fallbackPath;

        foreach (InputBinding binding in action.bindings)
        {
            if (binding.isComposite || binding.isPartOfComposite) continue;
            string path = binding.effectivePath;
            if (!string.IsNullOrWhiteSpace(path) && path.StartsWith("<Gamepad>/", StringComparison.OrdinalIgnoreCase))
                return path;
        }

        return fallbackPath;
    }

    /// <summary>
    /// Gamepad glyph for a binding path. Uses ASCII glyphs (A/B/X/Y, X/O/SQ/TR, labels) that the
    /// project fonts contain, matching the controller visualizer so no prompt renders as a missing box.
    /// </summary>
    public static string FormatGlyph(string bindingPath, bool playStation)
    {
        string control = bindingPath ?? string.Empty;
        int slash = control.LastIndexOf('/');
        if (slash >= 0 && slash + 1 < control.Length) control = control.Substring(slash + 1);

        switch (control)
        {
            case "buttonSouth": return playStation ? "X" : "A";
            case "buttonEast": return playStation ? "O" : "B";
            case "buttonWest": return playStation ? "SQ" : "X";
            case "buttonNorth": return playStation ? "TR" : "Y";
            case "leftShoulder": return playStation ? "L1" : "LB";
            case "rightShoulder": return playStation ? "R1" : "RB";
            case "leftTrigger": return playStation ? "L2" : "LT";
            case "rightTrigger": return playStation ? "R2" : "RT";
            case "start": return playStation ? "OPT" : "MENU";
            case "select": return playStation ? "SHARE" : "VIEW";
            case "leftStick": return "LS";
            case "rightStick": return "RS";
            case "dpad": return "D-PAD";
            default: return control;
        }
    }

    public static bool IsPlayStation(Gamepad gamepad)
    {
        if (gamepad == null) return false;
        if (gamepad is DualShockGamepad) return true;

        InputDeviceDescription description = gamepad.description;
        string haystack = $"{gamepad.layout} {description.product} {description.manufacturer}";
        return haystack.IndexOf("Dual", StringComparison.OrdinalIgnoreCase) >= 0
               || haystack.IndexOf("PlayStation", StringComparison.OrdinalIgnoreCase) >= 0
               || haystack.IndexOf("PS4", StringComparison.OrdinalIgnoreCase) >= 0
               || haystack.IndexOf("PS5", StringComparison.OrdinalIgnoreCase) >= 0
               || haystack.IndexOf("Sony", StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
