using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// <summary>The keyboard key of the Interact action, wherever the player has rebound it.</summary>
public static class InteractKey
{
    public static bool WasPressedThisFrame()
    {
        InputAction action = InputSystem.actions != null ? InputSystem.actions.FindAction("Player/Interact") : null;
        if (action == null || Keyboard.current == null) return false;

        foreach (InputBinding binding in action.bindings)
        {
            string path = binding.effectivePath;
            if (string.IsNullOrEmpty(path) || path.StartsWith("<Gamepad>")) continue;

            if (InputSystem.FindControl(path) is ButtonControl key && key.wasPressedThisFrame) return true;
        }

        return false;
    }
}
