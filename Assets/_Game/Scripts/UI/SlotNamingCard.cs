using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The naming card opened for an empty save slot: a pre-filled random performer name (max 14
/// characters), "Another name" to reroll it, confirm to take the stage or Esc / East / Cancel
/// to go back. Leaving the field blank falls back to the suggested default.
/// </summary>
public class SlotNamingCard : MonoBehaviour
{
    [SerializeField] private TMP_InputField nameInput;
    [SerializeField] private Button anotherNameButton;
    [SerializeField] private Button submitButton;
    [SerializeField] private Button cancelButton;

    public event Action<string> Submitted;
    public event Action Cancelled;

    public bool IsOpen { get; private set; }

    private string _defaultName = string.Empty;
    private bool _wired;
    private int _openedFrame;

    private void Awake() => EnsureWired();

    private void EnsureWired()
    {
        if (_wired) return;
        _wired = true;

        if (nameInput != null)
        {
            nameInput.characterLimit = PerformerNames.MaxLength;
            nameInput.lineType = TMP_InputField.LineType.SingleLine;
        }

        if (anotherNameButton != null) anotherNameButton.onClick.AddListener(Reroll);
        if (submitButton != null) submitButton.onClick.AddListener(Submit);
        if (cancelButton != null) cancelButton.onClick.AddListener(Cancel);
        CancelRelay.AddTo(gameObject, Cancel);
    }

    public void Open(string suggestedName)
    {
        EnsureWired();
        _defaultName = PerformerNames.Resolve(suggestedName, null);
        _openedFrame = Time.frameCount;
        IsOpen = true;
        gameObject.SetActive(true);

        if (nameInput != null)
        {
            nameInput.characterLimit = PerformerNames.MaxLength;
            nameInput.text = _defaultName;
            nameInput.ActivateInputField();
            SelectAll();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(nameInput.gameObject);
        }

        MenuInputGuard.Hold(this);
    }

    public void Close()
    {
        if (IsOpen && nameInput != null) nameInput.DeactivateInputField();
        IsOpen = false;
        if (gameObject.activeSelf) gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!IsOpen || Time.frameCount == _openedFrame) return;

        Keyboard keyboard = Keyboard.current;
        Gamepad gamepad = Gamepad.current;
        bool cancel = (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                      || (gamepad != null && gamepad.buttonEast.wasPressedThisFrame);
        if (cancel)
        {
            Cancel();
            return;
        }

        GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        bool submit = (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                      || (gamepad != null && gamepad.buttonSouth.wasPressedThisFrame);
        if (submit && nameInput != null && selected == nameInput.gameObject) Submit();
    }

    private void Reroll()
    {
        if (!IsOpen || nameInput == null) return;

        _defaultName = PerformerNames.RandomDefaultExcept(nameInput.text);
        nameInput.text = _defaultName;
        nameInput.ActivateInputField();
        SelectAll();
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(nameInput.gameObject);
    }

    private void SelectAll()
    {
        nameInput.caretPosition = nameInput.text.Length;
        nameInput.selectionAnchorPosition = 0;
        nameInput.selectionFocusPosition = nameInput.text.Length;
    }

    private void Submit()
    {
        if (!IsOpen) return;

        string typed = nameInput != null ? nameInput.text : string.Empty;
        string resolved = PerformerNames.Resolve(typed, _defaultName);
        IsOpen = false;
        Submitted?.Invoke(resolved);
    }

    private void Cancel()
    {
        if (!IsOpen) return;

        IsOpen = false;
        Cancelled?.Invoke();
    }
}
