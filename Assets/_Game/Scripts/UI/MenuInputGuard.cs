using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Two input rules the Canvas menu screens share, kept on the menu's root canvas:
/// - Right after a screen changes, pointer clicks are ignored for a moment. Otherwise the second
///   click of a double-click lands on whatever the new screen put under the cursor: a save's PLAY
///   under RESUME, the dialog's DELETE under the slot's DELETE, a slot under KEEP.
/// - Keyboard / gamepad input needs a selected control (arrows, Submit, Esc / B only reach one),
///   so when the selection was cleared by the pointer the last control is selected again as soon
///   as the player starts using the keyboard or a gamepad. Pointer-only use may leave nothing
///   selected while hovering empty space.
/// The views call Hold() whenever they show something; the guard adds itself the first time.
/// </summary>
public class MenuInputGuard : MonoBehaviour
{
    // Longer than a quick double-click, shorter than a deliberate second click.
    private const float ClickPauseSeconds = 0.35f;

    private CanvasGroup _group;
    private float _clicksBackAt = -1f;
    private GameObject _lastSelected;

    /// <summary>Ignores pointer clicks on the menu that <paramref name="view"/> belongs to for a moment.</summary>
    public static void Hold(Component view)
    {
        Canvas canvas = view.GetComponentInParent<Canvas>(true);
        if (canvas == null) return;

        GameObject root = canvas.rootCanvas.gameObject;
        if (!root.TryGetComponent(out MenuInputGuard guard))
        {
            guard = root.AddComponent<MenuInputGuard>();
        }

        guard.PauseClicks();
    }

    private void PauseClicks()
    {
        if (_group == null && !TryGetComponent(out _group))
        {
            _group = gameObject.AddComponent<CanvasGroup>();
        }

        _group.blocksRaycasts = false;
        _clicksBackAt = Time.unscaledTime + ClickPauseSeconds;
    }

    private void Update()
    {
        if (_clicksBackAt >= 0f && Time.unscaledTime >= _clicksBackAt)
        {
            _group.blocksRaycasts = true;
            _clicksBackAt = -1f;
        }

        KeepSelection();
    }

    private void KeepSelection()
    {
        EventSystem events = EventSystem.current;
        if (events == null) return;

        GameObject selected = events.currentSelectedGameObject;
        if (selected != null)
        {
            if (selected.activeInHierarchy && selected.transform.IsChildOf(transform)) _lastSelected = selected;
            return;
        }

        if (!KeyboardOrGamepadPressed()) return;
        if (_lastSelected != null && _lastSelected.activeInHierarchy)
        {
            events.SetSelectedGameObject(_lastSelected);
        }
    }

    private static bool KeyboardOrGamepadPressed()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.anyKey.wasPressedThisFrame) return true;

        Gamepad gamepad = Gamepad.current;
        if (gamepad == null) return false;
        if (gamepad.leftStick.ReadValue().sqrMagnitude >= 0.25f) return true;
        if (gamepad.rightStick.ReadValue().sqrMagnitude >= 0.25f) return true;
        return gamepad.buttonSouth.wasPressedThisFrame
               || gamepad.buttonNorth.wasPressedThisFrame
               || gamepad.buttonEast.wasPressedThisFrame
               || gamepad.buttonWest.wasPressedThisFrame
               || gamepad.dpad.up.wasPressedThisFrame
               || gamepad.dpad.down.wasPressedThisFrame
               || gamepad.dpad.left.wasPressedThisFrame
               || gamepad.dpad.right.wasPressedThisFrame
               || gamepad.leftShoulder.wasPressedThisFrame
               || gamepad.rightShoulder.wasPressedThisFrame
               || gamepad.leftStickButton.wasPressedThisFrame
               || gamepad.rightStickButton.wasPressedThisFrame
               || gamepad.startButton.wasPressedThisFrame
               || gamepad.selectButton.wasPressedThisFrame;
    }
}
