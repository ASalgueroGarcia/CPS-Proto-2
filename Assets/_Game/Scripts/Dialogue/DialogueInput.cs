using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The player's controls during a conversation: Interact, Submit or a click advance; up / down and
/// Interact or Submit choose; holding Tab (East on a gamepad) skips.
/// </summary>
public class DialogueInput : MonoBehaviour
{
    private InputAction _skip;
    private bool _holdingSkip;
    private int _lastDirection;

    private void Awake()
    {
        _skip = new InputAction("SkipDialogue", InputActionType.Button);
        _skip.AddBinding("<Keyboard>/tab");
        _skip.AddBinding("<Gamepad>/buttonEast");
    }

    private void OnEnable() => _skip.Enable();
    private void OnDisable() => _skip.Disable();
    private void OnDestroy() => _skip.Dispose();

    private void Update()
    {
        DialogueManager dialogue = DialogueManager.Instance;
        if (dialogue == null || !dialogue.IsConversationActive || DialogueManager.IsGamePaused) return;

        if (_skip.WasPressedThisFrame())
        {
            _holdingSkip = true;
            dialogue.OnSkipInputStarted();
        }
        else if (_holdingSkip && !_skip.IsPressed())
        {
            _holdingSkip = false;
            dialogue.OnSkipInputCanceled();
        }

        bool confirm = WasPressed("Player/Interact") || WasPressed("UI/Submit");

        // One action per press: the press that brings up the choices must not also pick one.
        if (dialogue.HasActiveChoices)
        {
            int direction = ReadDirection();
            if (direction != 0 && direction != _lastDirection) dialogue.OnNavigationChoiceInput(direction);
            _lastDirection = direction;

            // Clicks are left to the choice slots, which know which option is under the pointer.
            if (confirm) dialogue.OnConfirmChoiceInput();
        }
        else if (confirm || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame))
        {
            dialogue.OnAdvanceInput();
        }
    }

    // Up is the previous option, down the next one.
    private static int ReadDirection()
    {
        InputAction navigate = Find("UI/Navigate");
        float y = navigate != null ? navigate.ReadValue<Vector2>().y : 0f;
        return y > 0.5f ? -1 : y < -0.5f ? 1 : 0;
    }

    private static bool WasPressed(string action) => Find(action)?.WasPressedThisFrame() ?? false;

    private static InputAction Find(string name)
    {
        InputAction action = InputSystem.actions != null ? InputSystem.actions.FindAction(name) : null;
        if (action != null && !action.enabled) action.Enable();
        return action;
    }
}
