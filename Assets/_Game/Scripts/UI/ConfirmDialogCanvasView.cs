using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The Canvas version of IConfirmDialog: a message with Yes / No over the menu. "No" is
/// selected first, so a stray Submit press can't delete a save.
/// </summary>
public class ConfirmDialogCanvasView : MonoBehaviour, IConfirmDialog
{
    [SerializeField] private GameObject panel;
    [SerializeField] private TextMeshProUGUI message;
    [SerializeField] private Button yesButton;
    [SerializeField] private Button noButton;

    private Action<bool> _onAnswer;
    private GameObject _previousSelection;

    private void Awake()
    {
        yesButton.onClick.AddListener(() => Answer(true));
        noButton.onClick.AddListener(() => Answer(false));

        // Keep keyboard / gamepad focus inside the dialog: automatic navigation would wander to the
        // buttons behind it (Left from KEEP landed on the slot's own DELETE).
        yesButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = noButton, selectOnRight = noButton };
        noButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = yesButton, selectOnRight = yesButton };

        // Esc / B answers like KEEP: backing out never deletes anything.
        MenuPointerScope.Attach(panel);
        CancelRelay.AddTo(panel, () => Answer(false));
        panel.SetActive(false);
    }

    public void Ask(string question, Action<bool> onAnswer)
    {
        _onAnswer = onAnswer;
        message.text = question;
        MenuPointerScope.Attach(panel);
        panel.SetActive(true);
        MenuInputGuard.Hold(this);

        if (EventSystem.current != null)
        {
            _previousSelection = EventSystem.current.currentSelectedGameObject;
            EventSystem.current.SetSelectedGameObject(noButton.gameObject);
        }
    }

    private void Answer(bool confirmed)
    {
        panel.SetActive(false);
        MenuInputGuard.Hold(this);
        if (EventSystem.current != null && _previousSelection != null && _previousSelection.activeInHierarchy)
        {
            EventSystem.current.SetSelectedGameObject(_previousSelection);
        }

        Action<bool> callback = _onAnswer;
        _onAnswer = null;
        callback?.Invoke(confirmed);
    }
}
