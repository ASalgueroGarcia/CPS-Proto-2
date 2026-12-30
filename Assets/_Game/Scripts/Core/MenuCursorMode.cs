using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

/// <summary>
/// Follows the last input device while a menu is open: keyboard / gamepad navigation hides the
/// mouse pointer and turns off pointer hover so no hovered control competes with the selected one.
/// Moving or clicking the mouse brings the pointer and hover back. Outside menus nothing changes.
/// </summary>
// Run before EventSystem (-1000), so hover is gone (and restored) in the same frame.
[DefaultExecutionOrder(-3000)]
public class MenuCursorMode : MonoBehaviour
{
    private const float MouseMoveThresholdSq = 0.01f;
    private const float StickThreshold = 0.5f;

    private static MenuCursorMode _instance;
    private readonly List<GraphicRaycaster> _suppressedRaycasters = new List<GraphicRaycaster>();
    private int _scopeCount;
    private bool _keyboardMode;
    private bool _hasMousePosition;
    private bool _stickHeld;
    private bool _pointerHidden;
    private Vector2 _lastMousePosition;

    /// <summary>True while a menu is open and the pointer is hidden for keyboard / gamepad control.</summary>
    public static bool IsPointerHidden => _instance != null && _instance._pointerHidden;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        EnsureInstance();
    }

    private static MenuCursorMode EnsureInstance()
    {
        if (_instance != null) return _instance;

        var host = new GameObject("@MenuCursorMode");
        DontDestroyOnLoad(host);
        _instance = host.AddComponent<MenuCursorMode>();
        return _instance;
    }

    public static void EnterScope()
    {
        MenuCursorMode mode = EnsureInstance();
        mode._scopeCount++;
    }

    public static void ExitScope()
    {
        if (_instance == null) return;

        _instance._scopeCount = Mathf.Max(0, _instance._scopeCount - 1);
        if (_instance._scopeCount == 0) _instance.RestorePointer();
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    private void Update()
    {
        bool pointerActive = ReadMouse();
        bool navigation = NavigationPressedThisFrame();
        if (navigation) _keyboardMode = true;
        else if (pointerActive) _keyboardMode = false;

        if (_scopeCount <= 0)
        {
            RestorePointer();
            return;
        }

        if (_keyboardMode)
        {
            if (!_pointerHidden)
            {
                _pointerHidden = true;
                Cursor.visible = false;
            }
            SuppressRaycasters();
        }
        else
        {
            RestorePointer();
        }
    }

    private bool ReadMouse()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null)
        {
            _hasMousePosition = false;
            return false;
        }

        Vector2 position = mouse.position.ReadValue();
        bool moved = false;
        if (!_hasMousePosition)
        {
            _hasMousePosition = true;
        }
        else
        {
            moved = (position - _lastMousePosition).sqrMagnitude >= MouseMoveThresholdSq
                    || mouse.delta.ReadValue().sqrMagnitude >= MouseMoveThresholdSq;
        }
        _lastMousePosition = position;

        bool pressed = mouse.leftButton.wasPressedThisFrame
                       || mouse.rightButton.wasPressedThisFrame
                       || mouse.middleButton.wasPressedThisFrame;
        return moved || pressed;
    }

    private bool NavigationPressedThisFrame()
    {
        Keyboard keyboard = Keyboard.current;
        bool keyboardPressed = keyboard != null && keyboard.anyKey.wasPressedThisFrame;

        Gamepad gamepad = Gamepad.current;
        bool gamepadPressed = false;
        bool stickStarted = false;
        if (gamepad == null)
        {
            _stickHeld = false;
        }
        else
        {
            bool stickPushed = gamepad.leftStick.ReadValue().sqrMagnitude >= StickThreshold * StickThreshold;
            stickStarted = stickPushed && !_stickHeld;
            _stickHeld = stickPushed;
            foreach (InputControl control in gamepad.allControls)
            {
                if (control is ButtonControl button && button.wasPressedThisFrame)
                {
                    gamepadPressed = true;
                    break;
                }
            }
        }

        return keyboardPressed || gamepadPressed || stickStarted;
    }

    // Turning off the active raycasters makes the UI input module send PointerExit to whatever was
    // hovered and keeps it from hovering anything else while the pointer is hidden and parked.
    private void SuppressRaycasters()
    {
        GraphicRaycaster[] raycasters = FindObjectsByType<GraphicRaycaster>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < raycasters.Length; i++)
        {
            GraphicRaycaster raycaster = raycasters[i];
            if (raycaster == null || !raycaster.enabled) continue;
            _suppressedRaycasters.Add(raycaster);
            raycaster.enabled = false;
        }
    }

    private void RestorePointer()
    {
        for (int i = 0; i < _suppressedRaycasters.Count; i++)
        {
            GraphicRaycaster raycaster = _suppressedRaycasters[i];
            if (raycaster != null) raycaster.enabled = true;
        }
        _suppressedRaycasters.Clear();

        if (!_pointerHidden) return;
        _pointerHidden = false;
        Cursor.visible = true;
    }
}
