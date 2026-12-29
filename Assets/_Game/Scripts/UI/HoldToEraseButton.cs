using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Pointer half of "hold to erase" on a card's erase control. Keyboard Delete / Backspace and
/// gamepad Triangle (North) are polled by SlotCard while its card has focus.
/// </summary>
public class HoldToEraseButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private SlotCard _card;

    private void Awake() => _card = GetComponentInParent<SlotCard>();

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) SetHeld(true);
    }

    public void OnPointerUp(PointerEventData eventData) => SetHeld(false);

    public void OnPointerExit(PointerEventData eventData) => SetHeld(false);

    private void OnDisable() => SetHeld(false);

    private void SetHeld(bool held)
    {
        if (_card == null) _card = GetComponentInParent<SlotCard>();
        if (_card != null) _card.SetPointerEraseHeld(held);
    }
}
