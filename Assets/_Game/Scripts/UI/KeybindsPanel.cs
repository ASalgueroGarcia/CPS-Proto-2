using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Keybinds page of the settings book (GDD > Menus > Settings Menu). Auto-detects Keyboard/Mouse
/// vs Gamepad via InputDeviceTracker, switches between stylized non-1:1 diagrams, drives modular
/// controller layout presets from ControllerPresetCatalog (left and right trigger), and rebinds keys.
/// </summary>
public partial class KeybindsPanel : MonoBehaviour
{
    private static ControllerRebindService sharedRebindService;
    private static InputActionAsset sharedActionAsset;

    [Header("Schemes")]
    [SerializeField] private GameObject keyboardScheme;
    [SerializeField] private GameObject gamepadScheme;
    [SerializeField] private TMP_Text activeDeviceLabel;

    [Header("Visualizers")]
    [SerializeField] private ControllerVisualizerView controllerVisualizer;

    [Header("Controller Presets & Key Rebinding")]
    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private ControllerPresetCatalog presetCatalog;
    [SerializeField] private Button presetPreviousButton;
    [SerializeField] private Button presetNextButton;
    [SerializeField] private TMP_Text presetNameLabel;
    [SerializeField] private TMP_Text rebindStatusLabel;
    [Tooltip("Inactive row that the keyboard rebinding rows are copied from.")]
    [SerializeField] private RectTransform keyRowTemplate;

    private ControllerRebindService rebindService;
    private InputDeviceTracker deviceTracker;
    private bool listenersWired;
    private bool trackerSubscribed;
    private bool serviceSubscribed;
    private int lastRebindFinishFrame = -10;

    public bool IsGamepadSchemeActive { get; private set; }
    public bool IsRebinding => rebindService != null && rebindService.IsRebinding;
    public bool SuppressCancelInput => IsRebinding || (Time.frameCount - lastRebindFinishFrame) <= 1;
    public string ActivePresetDisplayName => presetNameLabel != null ? presetNameLabel.text : ResolvePresetDisplayName();
    public ControllerRebindService RebindService => rebindService;
    public ControllerPresetCatalog PresetCatalog => presetCatalog;
    public Button PresetPreviousButton => presetPreviousButton;
    public Button PresetNextButton => presetNextButton;

    public event Action<bool> SchemeVisibilityChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSharedService()
    {
        sharedRebindService?.Dispose();
        sharedRebindService = null;
        sharedActionAsset = null;
    }

    public static void ResetSharedServiceForTests() => ResetSharedService();

    private void Awake()
    {
        WireButtonListeners();
    }

    private void Start()
    {
        EnsureInitialized();
        RefreshAll();
    }

    // This component stays active while the page is closed, so the triggers only count when it shows.
    private void Update()
    {
        Gamepad pad = Gamepad.current;
        if (pad == null || gamepadScheme == null || !gamepadScheme.activeInHierarchy)
            return;

        if (pad.leftTrigger.wasPressedThisFrame) SelectPreviousPreset();
        else if (pad.rightTrigger.wasPressedThisFrame) SelectNextPreset();
    }

    private void OnEnable()
    {
        WireButtonListeners();
        EnsureInitialized();
        SubscribeTracker();
        SubscribeRebindService();
        RefreshAll();
    }

    private void OnDisable()
    {
        CancelRebindIfActive();
        UnsubscribeTracker();
        UnsubscribeRebindService();
    }

    private void OnDestroy()
    {
        CancelRebindIfActive();
        UnsubscribeTracker();
        UnsubscribeRebindService();
    }

    /// <summary>Injects explicit service/tracker instances (used by EditMode tests or custom hosts).</summary>
    public void Initialize(
        ControllerRebindService customService,
        InputDeviceTracker customTracker = null,
        ControllerPresetCatalog customCatalog = null)
    {
        UnsubscribeTracker();
        UnsubscribeRebindService();

        rebindService = customService;

        if (customCatalog != null)
            presetCatalog = customCatalog;
        else if (customService != null && customService.Catalog != null)
            presetCatalog = customService.Catalog;

        if (customTracker != null)
            deviceTracker = customTracker;

        WireButtonListeners();
        SubscribeTracker();
        SubscribeRebindService();
        RefreshAll();
    }

    /// <summary>Steps forward to the next preset in ControllerPresetCatalog (wrapping around).</summary>
    public void SelectNextPreset() => CyclePreset(1);

    /// <summary>Steps backward to the previous preset in ControllerPresetCatalog (wrapping around).</summary>
    public void SelectPreviousPreset() => CyclePreset(-1);

    /// <summary>Cycles modularly through all valid presets configured in ControllerPresetCatalog.</summary>
    public void CyclePreset(int direction)
    {
        EnsureInitialized();
        if (rebindService == null || direction == 0)
            return;

        List<ControllerPreset> presets = CollectAvailablePresets();
        if (presets.Count == 0)
            return;

        CancelRebindIfActive();

        int step = direction > 0 ? 1 : -1;
        int currentIndex = Mathf.Max(0, FindPresetIndex(presets, rebindService.ActivePresetId));
        int nextIndex = (currentIndex + step + presets.Count) % presets.Count;

        rebindService.ApplyPreset(presets[nextIndex].id);
        RefreshAll();
    }

    /// <summary>Cancels any active interactive rebind cleanly without closing the settings menu.</summary>
    public void CancelRebindIfActive()
    {
        if (rebindService == null || !rebindService.IsRebinding)
            return;

        listeningSlotId = null;
        lastRebindFinishFrame = Time.frameCount;
        rebindService.CancelInteractiveRebind();
        RefreshBindingsUI();
    }

    /// <summary>Syncs active input scheme visibility, preset label, rebind rows, and live diagrams.</summary>
    public void RefreshAll()
    {
        EnsureInitialized();

        InputDeviceKind activeDevice = deviceTracker != null
            ? deviceTracker.CurrentDevice
            : InputDeviceKind.KeyboardMouse;
        bool useGamepad = activeDevice == InputDeviceKind.Gamepad;

        // Only keys are rebound, so picking up the gamepad ends it.
        if (useGamepad)
            CancelRebindIfActive();

        bool schemeChanged = IsGamepadSchemeActive != useGamepad;
        IsGamepadSchemeActive = useGamepad;

        if (keyboardScheme != null)
            keyboardScheme.SetActive(!useGamepad);

        if (gamepadScheme != null)
            gamepadScheme.SetActive(useGamepad);

        UpdateActiveDeviceHeader(activeDevice, ResolveGamepadFamily());
        BuildKeyboardRows();
        RefreshBindingsUI();

        if (schemeChanged)
            SchemeVisibilityChanged?.Invoke(IsGamepadSchemeActive);
    }

    private void EnsureInitialized()
    {
        if (deviceTracker == null)
        {
            deviceTracker = InputDeviceTracker.Instance != null
                ? InputDeviceTracker.Instance
                : InputDeviceTracker.EnsureInstance();
        }

        if (rebindService == null)
        {
            InputActionAsset actions = inputActions != null ? inputActions : InputSystem.actions;
            if (actions != null)
            {
                if (sharedRebindService != null && sharedActionAsset == actions)
                {
                    rebindService = sharedRebindService;
                }
                else
                {
                    rebindService = new ControllerRebindService(actions, presetCatalog, Services.Settings);
                    rebindService.LoadSavedBindings();
                    sharedRebindService = rebindService;
                    sharedActionAsset = actions;
                }
            }
        }
    }

    private void WireButtonListeners()
    {
        if (listenersWired)
            return;

        listenersWired = true;

        if (presetPreviousButton != null)
            presetPreviousButton.onClick.AddListener(SelectPreviousPreset);

        if (presetNextButton != null)
            presetNextButton.onClick.AddListener(SelectNextPreset);
    }

    private void SubscribeTracker()
    {
        if (trackerSubscribed || deviceTracker == null)
            return;

        trackerSubscribed = true;
        deviceTracker.DeviceChanged += OnDeviceChanged;
        deviceTracker.GamepadFamilyChanged += OnGamepadFamilyChanged;
    }

    private void UnsubscribeTracker()
    {
        if (!trackerSubscribed || deviceTracker == null)
            return;

        trackerSubscribed = false;
        deviceTracker.DeviceChanged -= OnDeviceChanged;
        deviceTracker.GamepadFamilyChanged -= OnGamepadFamilyChanged;
    }

    private void SubscribeRebindService()
    {
        if (serviceSubscribed || rebindService == null)
            return;

        serviceSubscribed = true;
        rebindService.BindingsChanged += OnBindingsChanged;
    }

    private void UnsubscribeRebindService()
    {
        if (!serviceSubscribed || rebindService == null)
            return;

        serviceSubscribed = false;
        rebindService.BindingsChanged -= OnBindingsChanged;
    }

    private void OnDeviceChanged(InputDeviceKind device)
    {
        RefreshAll();
    }

    private void OnGamepadFamilyChanged(GamepadFamily family)
    {
        RefreshAll();
    }

    private void OnBindingsChanged(string activePresetId)
    {
        RefreshBindingsUI();
    }

    private void RefreshBindingsUI()
    {
        GamepadFamily family = ResolveGamepadFamily();

        if (presetNameLabel != null)
            presetNameLabel.text = ResolvePresetDisplayName();

        if (rebindStatusLabel != null)
        {
            string previous = InputDeviceTracker.FormatGamepadBindingLabel("<Gamepad>/leftTrigger", family);
            string next = InputDeviceTracker.FormatGamepadBindingLabel("<Gamepad>/rightTrigger", family);
            rebindStatusLabel.text = $"{previous} / {next}: CHANGE PRESET  |  LIVE INPUT TESTER";
            LabelPresetButton(presetPreviousButton, $"< {previous}");
            LabelPresetButton(presetNextButton, $"{next} >");
        }

        RefreshKeyboardRows();

        if (controllerVisualizer != null)
            controllerVisualizer.RefreshBindings(rebindService, family);
    }

    private static void LabelPresetButton(Button button, string text)
    {
        TMP_Text label = button != null ? button.GetComponentInChildren<TMP_Text>(true) : null;
        if (label == null) return;

        label.enableAutoSizing = true;
        label.fontSizeMin = 10f;
        label.fontSizeMax = 22f;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.text = text;
    }

    private void UpdateActiveDeviceHeader(InputDeviceKind activeDevice, GamepadFamily family)
    {
        if (activeDeviceLabel == null)
            return;

        if (activeDevice == InputDeviceKind.KeyboardMouse)
        {
            activeDeviceLabel.text = "INPUT: KEYBOARD & MOUSE";
            return;
        }

        string familyText = family switch
        {
            GamepadFamily.PlayStation => "PLAYSTATION GAMEPAD",
            GamepadFamily.Xbox => "XBOX GAMEPAD",
            _ => "GAMEPAD"
        };
        activeDeviceLabel.text = $"INPUT: {familyText}";
    }

    private string ResolvePresetDisplayName()
    {
        string activeId = rebindService != null
            ? rebindService.ActivePresetId
            : ControllerPresetCatalog.DefaultPresetId;

        ControllerPresetCatalog catalog = presetCatalog != null
            ? presetCatalog
            : rebindService?.Catalog;

        if (catalog != null && catalog.TryGetPreset(activeId, out ControllerPreset match))
            return !string.IsNullOrWhiteSpace(match.displayName) ? match.displayName : match.id;

        if (string.Equals(activeId, ControllerPresetCatalog.ActionPresetId, StringComparison.OrdinalIgnoreCase))
            return "Action (Shoulders)";

        return "Classic (GDD)";
    }

    private List<ControllerPreset> CollectAvailablePresets()
    {
        var result = new List<ControllerPreset>();
        ControllerPresetCatalog catalog = presetCatalog != null
            ? presetCatalog
            : rebindService?.Catalog;

        if (catalog != null && catalog.Presets != null)
        {
            for (int i = 0; i < catalog.Presets.Count; i++)
            {
                ControllerPreset candidate = catalog.Presets[i];
                if (candidate == null || string.IsNullOrWhiteSpace(candidate.id))
                    continue;

                result.Add(candidate);
            }
        }

        if (result.Count == 0)
        {
            result.Add(ControllerPreset.CreateClassic());
            result.Add(ControllerPreset.CreateAction());
        }

        return result;
    }

    private static int FindPresetIndex(List<ControllerPreset> presets, string presetId)
    {
        if (string.IsNullOrWhiteSpace(presetId))
            return -1;

        for (int i = 0; i < presets.Count; i++)
        {
            if (string.Equals(presets[i].id, presetId, StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return -1;
    }

    private GamepadFamily ResolveGamepadFamily()
    {
        if (deviceTracker != null)
            return deviceTracker.CurrentGamepadFamily;

        return Gamepad.current != null
            ? InputDeviceTracker.DetectGamepadFamily(Gamepad.current)
            : GamepadFamily.Xbox;
    }
}
