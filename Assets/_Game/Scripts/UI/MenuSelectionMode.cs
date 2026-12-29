using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Keeps a menu's selection in step with the device the player is using.
/// Keyboard / gamepad keep a selected control (the first one by default, then wherever
/// navigation moved it). Moving the mouse switches to pointer selection: only the control under
/// the cursor is selected, and over empty space nothing is selected. The next keyboard / gamepad
/// input switches back and resumes from the last selected control.
/// </summary>
// EventSystem itself runs at -1000; restore selection before it so a restored control can still
// receive that frame's Move / Submit.
[DefaultExecutionOrder(-2000)]
public class MenuSelectionMode : MonoBehaviour
{
    private const float MouseMoveThresholdSq = 0.01f;
    private const float StickThreshold = 0.5f;

    [SerializeField] private Selectable firstSelected;

    private readonly List<RaycastResult> _raycasts = new List<RaycastResult>();
    private bool _hasMousePosition;
    private bool _pointerMode;
    private bool _stickHeld;
    private Vector2 _lastMousePosition;
    private GameObject _lastSelected;

    /// <summary>Adds the mode to <paramref name="panel"/> (if needed) and wires its default control.</summary>
    public static MenuSelectionMode Ensure(GameObject panel, Selectable first)
    {
        if (panel == null) return null;
        if (!panel.TryGetComponent(out MenuSelectionMode mode))
        {
            mode = panel.AddComponent<MenuSelectionMode>();
        }
        if (mode.firstSelected == null) mode.firstSelected = first;
        return mode;
    }

    private void OnEnable()
    {
        _hasMousePosition = false;
        _pointerMode = false;
        _stickHeld = false;
        _lastSelected = null;
        NormalizeHoverColors();
    }

    // Selectable shows Highlighted whenever the pointer is inside it, even while another control
    // is selected by keyboard. Hover is routed through selection instead, so pointer and keyboard
    // can never light two buttons at once.
    private void NormalizeHoverColors()
    {
        foreach (Selectable selectable in GetComponentsInChildren<Selectable>(true))
        {
            ColorBlock colors = selectable.colors;
            if (colors.highlightedColor == colors.normalColor) continue;
            colors.highlightedColor = colors.normalColor;
            selectable.colors = colors;
        }
    }

    private void Update()
    {
        EventSystem events = EventSystem.current;
        if (events == null) return;

        Mouse mouse = Mouse.current;
        bool pointerMoved = false;
        bool pointerPressed = false;
        if (mouse != null)
        {
            Vector2 position = mouse.position.ReadValue();
            if (!_hasMousePosition)
            {
                _lastMousePosition = position;
                _hasMousePosition = true;
            }
            else
            {
                pointerMoved = (position - _lastMousePosition).sqrMagnitude >= MouseMoveThresholdSq
                               || mouse.delta.ReadValue().sqrMagnitude >= MouseMoveThresholdSq;
                _lastMousePosition = position;
            }

            pointerPressed = mouse.leftButton.wasPressedThisFrame
                             || mouse.rightButton.wasPressedThisFrame
                             || mouse.middleButton.wasPressedThisFrame;
        }

        bool navigation = NavigationPressedThisFrame();
        if (navigation) _pointerMode = false;
        else if (pointerMoved || pointerPressed) _pointerMode = true;

        GameObject selected = events.currentSelectedGameObject;
        if (IsUsableSelection(selected)) _lastSelected = selected;

        if (_pointerMode)
        {
            SelectToPointer(events);
            return;
        }

        if (!IsUsableSelection(selected))
        {
            GameObject restore = IsUsableSelection(_lastSelected) ? _lastSelected : FirstSelection();
            if (restore != null) events.SetSelectedGameObject(restore);
        }
    }

    private void SelectToPointer(EventSystem events)
    {
        Selectable hovered = HoveredSelectable(events);
        GameObject target = hovered != null ? hovered.gameObject : null;
        if (target != null) _lastSelected = target;
        if (events.currentSelectedGameObject != target)
        {
            events.SetSelectedGameObject(target);
        }
    }

    private Selectable HoveredSelectable(EventSystem events)
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return null;

        var pointer = new PointerEventData(events) { position = mouse.position.ReadValue() };
        _raycasts.Clear();
        events.RaycastAll(pointer, _raycasts);
        if (_raycasts.Count == 0) return null;

        GameObject hit = _raycasts[0].gameObject;
        if (hit == null) return null;
        Selectable selectable = hit.GetComponentInParent<Selectable>();
        if (selectable == null || !selectable.transform.IsChildOf(transform)) return null;
        return selectable.IsInteractable() && selectable.gameObject.activeInHierarchy ? selectable : null;
    }

    private bool NavigationPressedThisFrame()
    {
        Keyboard keyboard = Keyboard.current;
        bool keyboardPressed = keyboard != null && keyboard.anyKey.wasPressedThisFrame;

        Gamepad gamepad = Gamepad.current;
        bool gamepadPressed = false;
        bool stickPushed = false;
        if (gamepad != null)
        {
            stickPushed = gamepad.leftStick.ReadValue().sqrMagnitude >= StickThreshold * StickThreshold;
            gamepadPressed = gamepad.buttonSouth.wasPressedThisFrame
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

        bool stickStarted = stickPushed && !_stickHeld;
        _stickHeld = stickPushed;
        return keyboardPressed || gamepadPressed || stickStarted;
    }

    private bool IsUsableSelection(GameObject candidate)
    {
        if (candidate == null || !candidate.activeInHierarchy || !candidate.transform.IsChildOf(transform))
            return false;
        return candidate.TryGetComponent(out Selectable selectable) && selectable.IsInteractable();
    }

    private GameObject FirstSelection()
    {
        if (firstSelected != null && IsUsableSelection(firstSelected.gameObject))
            return firstSelected.gameObject;

        foreach (Selectable selectable in GetComponentsInChildren<Selectable>(false))
        {
            if (IsUsableSelection(selectable.gameObject)) return selectable.gameObject;
        }
        return null;
    }
}
