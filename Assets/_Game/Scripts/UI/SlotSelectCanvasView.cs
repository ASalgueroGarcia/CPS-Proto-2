using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The Canvas version of ISlotSelectView: three SlotCards, a Back button and the naming card.
/// It only displays slots and reports choices; SlotSelectPresenter does the rest.
/// </summary>
public class SlotSelectCanvasView : MonoBehaviour, ISlotSelectView
{
    [SerializeField] private GameObject panel;
    [Tooltip("One card per save slot, in slot order.")]
    [SerializeField] private SlotCard[] cards;
    [SerializeField] private Button backButton;
    [Tooltip("Opened when an empty slot is taken, to name the performer.")]
    [SerializeField] private SlotNamingCard namingCard;

    public event Action<int> SlotChosen;
    public event Action<int> EraseRequested;
    public event Action<string> PerformerNameSubmitted;
    public event Action PerformerNameCancelled;
    public event Action BackRequested;

    private int _preselected;
    private int _focusedSlot = -1;
    private bool _focusedErase;

    private void Awake()
    {
        for (int slot = 0; slot < cards.Length; slot++)
        {
            cards[slot].Bind(slot, chosen => SlotChosen?.Invoke(chosen), erased => EraseRequested?.Invoke(erased));
        }

        CancelRelay.AddTo(panel, Back);
        if (namingCard == null)
        {
            // Taking an empty slot waits for the naming card, so without it the screen would take no input.
            Debug.LogError("[SlotSelectCanvasView] No SlotNamingCard wired - taking an empty slot can't finish.", this);
            return;
        }

        namingCard.Submitted += OnNamingSubmitted;
        namingCard.Cancelled += OnNamingCancelled;
        namingCard.Close();
    }

    private void OnDestroy()
    {
        if (namingCard == null) return;
        namingCard.Submitted -= OnNamingSubmitted;
        namingCard.Cancelled -= OnNamingCancelled;
    }

    private void OnNamingSubmitted(string name) => PerformerNameSubmitted?.Invoke(name);

    private void OnNamingCancelled() => PerformerNameCancelled?.Invoke();

    /// <summary>Back button OnClick target.</summary>
    public void Back() => BackRequested?.Invoke();

    public void SetSlots(IReadOnlyList<SlotSummary> slots, int preselectedSlot)
    {
        for (int slot = 0; slot < cards.Length && slot < slots.Count; slot++)
        {
            cards[slot].Show(slots[slot]);
        }

        _preselected = preselectedSlot;

        // Redrawn while up (after an erase): the focused control may just have been hidden.
        GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (panel.activeInHierarchy && (selected == null || !selected.activeInHierarchy))
        {
            SelectPreselected();
        }

        RefreshFocus();
    }

    public void OpenNaming(int slot, string suggestedName)
    {
        _focusedSlot = -1;
        for (int i = 0; i < cards.Length; i++) cards[i].SetFocused(false);
        if (namingCard != null) namingCard.Open(suggestedName);
    }

    public void CloseNaming()
    {
        if (namingCard != null) namingCard.Close();
        RefreshFocus();
    }

    public void Show(Action onShown = null)
    {
        if (namingCard != null) namingCard.Close();
        panel.SetActive(true);
        MenuInputGuard.Hold(this);
        SelectPreselected();
        RefreshFocus();
        onShown?.Invoke();
    }

    public void Hide(Action onHidden = null)
    {
        if (namingCard != null) namingCard.Close();
        panel.SetActive(false);
        onHidden?.Invoke();
    }

    private void Update()
    {
        if (panel.activeInHierarchy) RefreshFocus();
    }

    private void RefreshFocus()
    {
        int focused = -1;
        bool erase = false;
        if (namingCard == null || !namingCard.IsOpen)
        {
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected != null)
            {
                for (int i = 0; i < cards.Length; i++)
                {
                    if (!cards[i].Contains(selected)) continue;
                    focused = i;
                    erase = cards[i].ContainsErase(selected);
                    break;
                }
            }
        }

        if (focused == _focusedSlot && erase == _focusedErase) return;
        _focusedSlot = focused;
        _focusedErase = erase;
        for (int i = 0; i < cards.Length; i++) cards[i].SetFocused(i == focused, i == focused && erase);
    }

    private void SelectPreselected()
    {
        Selectable first = _preselected >= 0 && _preselected < cards.Length
            ? cards[_preselected].PlayButton
            : backButton;
        if (first != null && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(first.gameObject);
        }
    }
}
