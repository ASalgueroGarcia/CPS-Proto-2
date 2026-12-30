using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// <summary>
/// Two input rules the Canvas menu screens share, kept on the menu's root canvas:
/// - Right after a screen changes, pointer clicks are ignored for a moment so the second click of a
///   double-click can't land on whatever the new screen put under the cursor (a save's PLAY under
///   RESUME, a slot under KEEP).
/// - Focus never stays empty on the views that don't run MenuSelectionMode (slots, settings,
///   naming): when a pointer click clears the selection, the next keyboard / gamepad input selects
///   the last control again so navigation keeps working. MenuSelectionMode itself runs before
///   EventSystem and restores its own panel first, so this guard leaves that selection in place.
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
        if (view == null) return;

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

        RestoreFocusOnNavigation();
    }

    private void RestoreFocusOnNavigation()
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
        foreach (InputControl control in gamepad.allControls)
        {
            if (control is ButtonControl button && button.wasPressedThisFrame) return true;
        }
        return false;
    }
}
