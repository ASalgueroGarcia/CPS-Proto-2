using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// One save slot card: shows the performer's name, act and scene, time played and its action
/// strip; selecting it takes the place and holding erase on it erases the slot. The focused card
/// lifts and brightens (GDD > Interface > Menus > Save Slots). The wording comes from
/// SlotCardText, so an in-world slot view says exactly the same.
/// </summary>
public class SlotCard : MonoBehaviour
{
    /// <summary>How long erase has to be held before the slot is erased.</summary>
    public const float HoldToEraseSeconds = 1.1f;

    // TMP SDF softens glyph edges as _Sharpness goes below 0; this is the defocus at full hold.
    private const float EraseBlurSharpness = -0.8f;
    private const float EraseBlurReachSeconds = HoldToEraseSeconds * 0.7f;
    private static readonly int SharpnessProperty = Shader.PropertyToID("_Sharpness");

    /// <summary>The border color of the card under the cursor.</summary>
    public static readonly Color GoldBorder = new Color(0.85f, 0.65f, 0.24f, 1f);
    private static readonly Color FocusedStripBand = new Color(0.72f, 0.2f, 0.16f, 1f);

    [Header("Card")]
    [SerializeField] private Button playButton;
    [SerializeField] private Button deleteButton;
    [SerializeField] private TextMeshProUGUI title;
    [SerializeField] private TextMeshProUGUI details;

    [Header("Action Strip")]
    [SerializeField] private TextMeshProUGUI stripLabel;
    [SerializeField] private Image stripBand;

    [Header("Focus Look")]
    [Tooltip("The card's paper; brightens while the card is focused.")]
    [SerializeField] private Image cardPaper;
    [Tooltip("The card's ink outline; turns gold while the card is focused.")]
    [SerializeField] private Outline cardOutline;

    [Header("Hold to Erase")]
    [SerializeField] private TextMeshProUGUI deleteLabel;
    [SerializeField] private Image eraseProgress;

    private int _slot;
    private SlotSummary _summary;
    private Action<int> _onChosen;
    private Action<int> _onErase;
    private bool _bound;
    private bool _focused;
    private bool _eraseControl;
    private bool _pointerEraseHeld;
    private bool _eraseStrip;
    private float _eraseHeld;
    private bool _erasing;
    private Color _paperColor;
    private Color _outlineColor;
    private Color _stripBandColor;
    private Material _titleMaterial;
    private Material _detailsMaterial;
    private float _appliedSharpness;

    public Button PlayButton => playButton;

    private void Awake()
    {
        if (cardPaper != null) _paperColor = cardPaper.color;
        if (cardOutline != null) _outlineColor = cardOutline.effectColor;
        if (stripBand != null) _stripBandColor = stripBand.color;
    }

    public void Bind(int slot, Action<int> onChosen, Action<int> onErase)
    {
        _slot = slot;
        _onChosen = onChosen;
        _onErase = onErase;
        if (_bound) return;
        _bound = true;
        playButton.onClick.AddListener(() => _onChosen?.Invoke(_slot));
    }

    public void Show(SlotSummary summary)
    {
        _summary = summary;
        title.text = SlotCardText.Title(summary);
        details.text = SlotCardText.Details(summary);
        deleteButton.gameObject.SetActive(summary.Exists);
        if (deleteLabel != null) deleteLabel.text = SlotCardText.StripHoldToErase;
        ResetErase();
        ApplyStrip();
    }

    /// <summary>
    /// Whether keyboard / gamepad focus is on this card, and whether it sits on the erase control:
    /// only a focused card shows its action strip, and it says what the focused control does.
    /// </summary>
    public void SetFocused(bool focused, bool eraseControl = false)
    {
        eraseControl &= focused;
        if (_focused == focused && _eraseControl == eraseControl) return;

        _focused = focused;
        _eraseControl = eraseControl;
        ApplyFocus();
        ApplyStrip();
    }

    public bool Contains(GameObject target) =>
        target != null && target.transform.IsChildOf(transform);

    /// <summary>Whether <paramref name="target"/> is the card's erase control (or inside it).</summary>
    public bool ContainsErase(GameObject target) =>
        target != null && deleteButton != null && target.transform.IsChildOf(deleteButton.transform);

    /// <summary>Called by HoldToEraseButton while the pointer presses the card's erase control.</summary>
    public void SetPointerEraseHeld(bool held) => _pointerEraseHeld = held;

    private void ApplyFocus()
    {
        if (cardPaper != null) cardPaper.color = _focused ? Color.Lerp(_paperColor, Color.white, 0.18f) : _paperColor;
        if (cardOutline != null) cardOutline.effectColor = _focused ? GoldBorder : _outlineColor;
        if (stripBand != null) stripBand.color = _focused ? FocusedStripBand : _stripBandColor;
        transform.localScale = _focused ? Vector3.one * 1.03f : Vector3.one;
    }

    private void ApplyStrip()
    {
        if (stripLabel == null || _eraseStrip) return;
        if (_focused && _eraseControl)
        {
            stripLabel.text = SlotCardText.StripHoldToErase;
            return;
        }

        stripLabel.text = _summary == null
            ? SlotCardText.StripAtRest
            : SlotCardText.Strip(_summary, _focused);
    }

    private void Update()
    {
        if (_summary == null || !_summary.Exists)
        {
            ResetErase();
            return;
        }

        bool deviceHold = IsCardSelected() && IsEraseHeldOnDevice();
        if (!_pointerEraseHeld && !deviceHold)
        {
            ResetErase();
            return;
        }

        _eraseHeld += Time.unscaledDeltaTime;
        ShowEraseProgress();

        if (_eraseHeld < HoldToEraseSeconds || _erasing) return;

        _eraseHeld = 0f;
        _pointerEraseHeld = false;
        ApplyTextBlur(0f);
        if (eraseProgress != null) eraseProgress.fillAmount = 0f;
        _erasing = true;
        _onErase?.Invoke(_slot);
        _erasing = false;
    }

    private void OnDisable()
    {
        _pointerEraseHeld = false;
        ResetErase();
    }

    private bool IsCardSelected()
    {
        GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        return selected != null && selected.transform.IsChildOf(transform);
    }

    private static bool IsEraseHeldOnDevice()
    {
        Gamepad gamepad = Gamepad.current;
        if (gamepad != null && gamepad.buttonNorth.isPressed) return true;

        Keyboard keyboard = Keyboard.current;
        return keyboard != null && (keyboard.deleteKey.isPressed || keyboard.backspaceKey.isPressed);
    }

    private void ShowEraseProgress()
    {
        if (eraseProgress != null)
        {
            float progress = Mathf.Clamp01(_eraseHeld / HoldToEraseSeconds);
            eraseProgress.fillAmount = progress;
            Color color = eraseProgress.color;
            color.a = progress;
            eraseProgress.color = color;
        }

        if (!_eraseStrip)
        {
            _eraseStrip = true;
            if (stripLabel != null) stripLabel.text = SlotCardText.StripReleaseToKeep;
        }

        // Defocus the card's name and act as the hold progresses instead of covering them with text.
        ApplyTextBlur(Mathf.SmoothStep(0f, EraseBlurSharpness, Mathf.Clamp01(_eraseHeld / EraseBlurReachSeconds)));
    }

    private void ApplyTextBlur(float sharpness)
    {
        if (Mathf.Abs(sharpness - _appliedSharpness) < 0.005f) return;
        _appliedSharpness = sharpness;

        if (_titleMaterial == null && title != null) _titleMaterial = title.fontMaterial;
        if (_detailsMaterial == null && details != null) _detailsMaterial = details.fontMaterial;
        if (_titleMaterial != null) _titleMaterial.SetFloat(SharpnessProperty, sharpness);
        if (_detailsMaterial != null) _detailsMaterial.SetFloat(SharpnessProperty, sharpness);
    }

    private void ResetErase()
    {
        _eraseHeld = 0f;
        ApplyTextBlur(0f);
        if (eraseProgress != null)
        {
            eraseProgress.fillAmount = 0f;
            Color color = eraseProgress.color;
            color.a = 0f;
            eraseProgress.color = color;
        }

        if (!_eraseStrip) return;

        _eraseStrip = false;
        ApplyStrip();
    }
}
