using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>A button that plays its own press sound, so UIButtonSounds only adds the hover.</summary>
public interface IOwnPressSound
{
    UIButtonSounds.Kind Kind { get; }
}

/// <summary>
/// Hover and press sounds of a button. SoundManager adds it to every button that lacks one, as
/// wooden; add it by hand and pick Ticket for the ticket buttons.
/// </summary>
[RequireComponent(typeof(Button))]
public class UIButtonSounds : MonoBehaviour, IPointerEnterHandler, ISelectHandler, IPointerClickHandler, ISubmitHandler
{
    public enum Kind { Wooden, Ticket }

    [SerializeField] private Kind kind = Kind.Wooden;

    public void OnPointerEnter(PointerEventData eventData) => Hover();
    public void OnSelect(BaseEventData eventData) => Hover();
    public void OnPointerClick(PointerEventData eventData) => Press();
    public void OnSubmit(BaseEventData eventData) => Press();

    private Kind Current => TryGetComponent(out IOwnPressSound own) ? own.Kind : kind;

    private void Hover() => PlayIfUsable(Current == Kind.Ticket ? SoundId.TicketHover : SoundId.WoodHover);

    private void Press()
    {
        if (TryGetComponent(out IOwnPressSound _)) return;
        PlayIfUsable(Current == Kind.Ticket ? SoundId.TicketPress : SoundId.WoodPress);
    }

    private void PlayIfUsable(SoundId id)
    {
        if (TryGetComponent(out Button button) && button.IsInteractable()) Sfx.Play(id);
    }
}
