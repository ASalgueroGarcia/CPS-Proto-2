using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The theatre poster in the lobby / shop. Walk up to it and press Interact (E / the bound
/// gamepad Interact button) to open the act select screen.
/// </summary>
[RequireComponent(typeof(Collider))]
public class ActPoster : MonoBehaviour
{
    [Tooltip("Left empty, the first ActSelectScreen in the loaded scenes is used.")]
    [SerializeField] private ActSelectScreen actSelectScreen;
    [SerializeField] private GameObject interactPrompt;

    private bool _playerNear;

    private void Start()
    {
        if (actSelectScreen == null)
        {
            actSelectScreen = FindFirstObjectByType<ActSelectScreen>(FindObjectsInactive.Include);
        }

        if (actSelectScreen == null)
        {
            Debug.LogError("[ActPoster] No ActSelectScreen found - the poster can't open.", this);
        }

        InputPromptLabel.AddTo(interactPrompt, "Interact", "<Gamepad>/buttonWest");
        SetPrompt(false);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player")) SetPlayerNear(true);
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player")) SetPlayerNear(false);
    }

    private void OnDisable()
    {
        if (_playerNear) SetPlayerNear(false);
    }

    private void SetPlayerNear(bool near)
    {
        _playerNear = near;
        Player.InteractableInRange = near;
    }

    private void Update()
    {
        bool canOpen = _playerNear && actSelectScreen != null && !ActSelectScreen.IsOpen && !Player.IsPaused;
        SetPrompt(canOpen);

        if (canOpen && InteractPressed())
        {
            SetPrompt(false);
            actSelectScreen.Open();
        }
    }

    private static bool InteractPressed()
    {
        // The Interact action carries the player's preset and rebinds, so the press matches the
        // prompt. InteractKey stays as the keyboard fallback when the action is unavailable.
        InputAction interact = InputSystem.actions != null ? InputSystem.actions.FindAction("Player/Interact") : null;
        if (interact != null)
        {
            if (!interact.enabled) interact.Enable();
            if (interact.WasPressedThisFrame()) return true;
        }

        return InteractKey.WasPressedThisFrame();
    }

    private void SetPrompt(bool visible)
    {
        if (interactPrompt != null && interactPrompt.activeSelf != visible)
        {
            interactPrompt.SetActive(visible);
        }
    }
}
