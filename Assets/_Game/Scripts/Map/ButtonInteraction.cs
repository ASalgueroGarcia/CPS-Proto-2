using UnityEngine;

/// <summary>
/// A button whose press sound is called from its OnClick list (so it survives code that replaces the
/// button's runtime listeners). It only says which kind of button this is; the clips are in the sound libraries.
/// </summary>
public class ButtonInteraction : MonoBehaviour, IOwnPressSound
{
    [SerializeField] private UIButtonSounds.Kind kind = UIButtonSounds.Kind.Wooden;

    public UIButtonSounds.Kind Kind => kind;

    private void Awake()
    {
        // Buttons made after the scene loaded (the map nodes) still need the hover sound.
        if (GetComponent<UnityEngine.UI.Button>() != null && GetComponent<UIButtonSounds>() == null)
            gameObject.AddComponent<UIButtonSounds>();
    }

    public void PlayInteractionSfx()
    {
        Sfx.Play(kind == UIButtonSounds.Kind.Ticket ? SoundId.TicketPress : SoundId.WoodPress);
    }
}
