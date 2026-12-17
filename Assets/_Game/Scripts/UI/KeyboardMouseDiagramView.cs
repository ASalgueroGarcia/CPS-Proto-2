using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Stylized non-1:1 keyboard and mouse diagram for the Settings keybinds page. Highlights the
/// keycaps and mouse buttons as they are pressed.
/// </summary>
public class KeyboardMouseDiagramView : MonoBehaviour
{
    [Header("Keycap Graphics")]
    [SerializeField] private Image keyEscGraphic;
    [SerializeField] private Image keyWGraphic;
    [SerializeField] private Image keyAGraphic;
    [SerializeField] private Image keySGraphic;
    [SerializeField] private Image keyDGraphic;
    [SerializeField] private Image keyEGraphic;
    [SerializeField] private Image keyShiftGraphic;
    [SerializeField] private Image keySpaceGraphic;
    [SerializeField] private Image mouseLeftGraphic;
    [SerializeField] private Image mouseRightGraphic;

    [Header("Feedback Settings")]
    [Min(1f)]
    [SerializeField] private float activeScaleMultiplier = 1.12f;
    [SerializeField] private Color idleKeyColor = new Color(0.28f, 0.21f, 0.17f, 1f);
    [SerializeField] private Color activeKeyColor = new Color(0.95f, 0.72f, 0.2f, 1f);

    private void OnEnable()
    {
        ApplyState(false, false, false, false, false, false, false, false, false, false);
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;

        bool esc = keyboard != null && keyboard.escapeKey.isPressed;
        bool w = keyboard != null && keyboard.wKey.isPressed;
        bool a = keyboard != null && keyboard.aKey.isPressed;
        bool s = keyboard != null && keyboard.sKey.isPressed;
        bool d = keyboard != null && keyboard.dKey.isPressed;
        bool e = keyboard != null && keyboard.eKey.isPressed;
        bool shift = keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
        bool space = keyboard != null && keyboard.spaceKey.isPressed;
        bool lmb = mouse != null && mouse.leftButton.isPressed;
        bool rmb = mouse != null && mouse.rightButton.isPressed;

        ApplyState(esc, w, a, s, d, e, shift, space, lmb, rmb);
    }

    public void ApplyState(
        bool esc,
        bool w,
        bool a,
        bool s,
        bool d,
        bool e,
        bool shift,
        bool space,
        bool lmb,
        bool rmb)
    {
        ApplyKeyGraphic(keyEscGraphic, esc);
        ApplyKeyGraphic(keyWGraphic, w);
        ApplyKeyGraphic(keyAGraphic, a);
        ApplyKeyGraphic(keySGraphic, s);
        ApplyKeyGraphic(keyDGraphic, d);
        ApplyKeyGraphic(keyEGraphic, e);
        ApplyKeyGraphic(keyShiftGraphic, shift);
        ApplyKeyGraphic(keySpaceGraphic, space);
        ApplyKeyGraphic(mouseLeftGraphic, lmb);
        ApplyKeyGraphic(mouseRightGraphic, rmb);
    }

    private void ApplyKeyGraphic(Image graphic, bool active)
    {
        if (graphic == null)
            return;

        graphic.color = active ? activeKeyColor : idleKeyColor;
        float scale = active ? activeScaleMultiplier : 1f;
        graphic.rectTransform.localScale = new Vector3(scale, scale, 1f);
    }

}
