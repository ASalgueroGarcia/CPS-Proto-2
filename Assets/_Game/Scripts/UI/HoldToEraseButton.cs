using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Pointer half of "hold to erase" on a card's erase control. Keyboard Delete / Backspace and
/// gamepad Triangle (North) are polled by SlotCard while its card has focus.
/// </summary>
public class HoldToEraseButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private SlotCard _card;
    private bool _held;

    private void Awake() => _card = GetComponentInParent<SlotCard>();

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        _held = true;
        if (_card != null) _card.SetPointerEraseHeld(true);
    }

    public void OnPointerUp(PointerEventData eventData) => Release();

    public void OnPointerExit(PointerEventData eventData) => Release();

    private void OnDisable() => Release();

    private void Release()
    {
        if (!_held) return;
        _held = false;
        if (_card != null) _card.SetPointerEraseHeld(false);
    }
}
