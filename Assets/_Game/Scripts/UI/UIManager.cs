using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

public class UIManager : MonoBehaviour, ILateSpawnedManager
{
    [Header("PAUSE MENU")]
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private InputActionReference pauseAction;
    [SerializeField] private Button inGamePauseButton;
    [Tooltip("ISettingsView opened by the pause menu's Options button.")]
    [SerializeField] private MonoBehaviour settingsView;

    [Header("PLAYER UI")]
    [SerializeField] private TextMeshProUGUI healthText;
    [SerializeField] private TextMeshProUGUI speedText;
    [SerializeField] private TextMeshProUGUI damageText;
    [SerializeField] private TextMeshProUGUI specialCDText;
    [SerializeField] private TextMeshProUGUI comboText;
    [SerializeField] private TextMeshProUGUI coinsText;
    [SerializeField] private TextMeshProUGUI playerTicketsText;
    [SerializeField] private TextMeshProUGUI inventoryText;
    [SerializeField] private Slider playerHealthSlider;
    [SerializeField] private Image healthBar;
    [SerializeField] private Image cooldown;
    [SerializeField] private GameObject specialPrompt;
    [SerializeField] private GameObject attackPrompt;
    [SerializeField] private Color specialCoolingColor = new Color(0.86f, 0.86f, 0.86f);
    [SerializeField] private Color specialReadyColor = new Color(0.98f, 0.78f, 0.3f);
    
    [Header("CANVAS REFERENCES")]
    [SerializeField] private GameObject playerUICanvas;
    [SerializeField] private GameObject deathCanvas;
    [SerializeField] private Canvas mainMenuCanvas;
    [SerializeField] private GameObject eolCanvas;
    
    private bool _isPaused = false;
    private SettingsPresenter settingsPresenter;
    private bool settingsOpen;
    private Health _playerHealth;
    private PlayerStatsManager _playerStats;
    private Player _playerFsm;
    private static UIManager _instance;
    private Coroutine _restartAfterDeath;
    private bool _specialWasCooling;
    private GameObject _lastPauseSelection;
    private MenuSelectionMode _pauseSelectionMode;

    public static UIManager Instance => _instance;
    public bool IsPaused => _isPaused;
    public bool IsSettingsOpen => settingsOpen;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            gameObject.SetActive(false);
            Destroy(this.gameObject);
            return;
        }

        _instance = this;
        DontDestroyOnLoad(gameObject);
       
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
    }

    private void OnSceneUnloaded(Scene scene)
    {
        RefreshHUDVisibility();
    }

    // Spawned by ManagerBootstrapper after the first scene loaded: bind to that scene now.
    public void OnSpawnedIntoLoadedScene(Scene scene) => OnSceneLoaded(scene, LoadSceneMode.Single);

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Try to find the canvas if it's lost
        if (playerUICanvas == null)
        {
            playerUICanvas = FindChildByName(transform, "PlayerUICanvas");
        }

        // Force resume if entering a gameplay room to prevent being stuck in pause state
        if (scene.name == "SetScene")
        {
            Resume();
        }

        // Hide Player UI in Main Menu and Map Scene
        RefreshHUDVisibility();

        // Refresh references when a new scene is loaded
        _playerFsm = FindFirstObjectByType<Player>();
        _playerStats = PlayerStatsManager.Instance;
        
        // Unsubscribe from old health component if any
        if (_playerHealth != null)
        {
            _playerHealth.OnHealthChanged.RemoveListener(OnPlayerHealthChanged);
        }

        // FIND PLAYER HEALTH SPECIFICALLY via PlayerFSM to avoid finding enemies
        if (_playerFsm != null)
        {
            _playerHealth = _playerFsm.GetComponent<Health>();
            
            // Re-bind stats manager to new player when a new level is loaded additively
            if (PlayerStatsManager.Instance != null)
            {
                PlayerStatsManager.Instance.BindToPlayer();
            }
        }
        else
        {
            // Fallback: search for object tagged Player
            GameObject playerObj = GameObject.FindWithTag("Player");
            if (playerObj != null) _playerHealth = playerObj.GetComponent<Health>();
        }
        
        if (_playerHealth != null)
        {
            _playerHealth.OnHealthChanged.AddListener(OnPlayerHealthChanged);
            OnPlayerHealthChanged(_playerHealth.currentHealth, _playerHealth.maxHealth);
        }
    }

    private void OnPlayerHealthChanged(float current, float max)
    {
        if (playerHealthSlider != null)
        {
            
            //playerHealthSlider.maxValue = max;
            //playerHealthSlider.value = current;
            healthBar.fillAmount = current / max;
            //healthBar.rectTransform.rect.width = max * 300;

        }

        if (healthText != null)
        {
            healthText.text = $"{(int)current} / {(int)max}";
        }
    }

    private void RefreshHUDVisibility()
    {
        if (playerUICanvas == null) return;

        string currentBaseScene = SceneManager.GetActiveScene().name;
        bool isMenu = currentBaseScene == "MainMenu" || currentBaseScene == "UI_Basic";
        
        // HUD should be visible in ANY scene that isn't a menu, provided a player exists
        bool hasPlayer = _playerFsm != null || GameObject.FindWithTag("Player") != null;
        bool shouldBeVisible = !isMenu && hasPlayer;
        
        if (playerUICanvas.activeSelf != shouldBeVisible)
        {
            playerUICanvas.SetActive(shouldBeVisible);
        }

        // Clear text if hiding to prevent ghosting
        if (!shouldBeVisible && healthText != null) healthText.text = "";
    }

    private void Start()
    {
        _playerFsm = FindFirstObjectByType<Player>();
        _playerStats = FindFirstObjectByType<PlayerStatsManager>();

        if (playerUICanvas == null) playerUICanvas = FindChildByName(transform, "PlayerUICanvas");

        if (_playerHealth != null) _playerHealth.OnHealthChanged.RemoveListener(OnPlayerHealthChanged);
        
        // FIND PLAYER HEALTH SPECIFICALLY via PlayerFSM
        if (_playerFsm != null)
        {
            _playerHealth = _playerFsm.GetComponent<Health>();
        }
        else
        {
            GameObject playerObj = GameObject.FindWithTag("Player");
            if (playerObj != null) _playerHealth = playerObj.GetComponent<Health>();
        }
        
        if (_playerHealth != null)
        {
            _playerHealth.OnHealthChanged.AddListener(OnPlayerHealthChanged);
            OnPlayerHealthChanged(_playerHealth.currentHealth, _playerHealth.maxHealth);
        }

        // Try to find missing references in children
        if (playerHealthSlider == null) playerHealthSlider = GetComponentInChildren<Slider>(true);
        if (healthText == null || speedText == null || damageText == null || specialCDText == null || comboText == null || coinsText == null || playerTicketsText == null || inventoryText == null)
        {
            TextMeshProUGUI[] allTexts = GetComponentsInChildren<TextMeshProUGUI>(true);
            foreach (var txt in allTexts)
            {
                if (healthText == null && txt.name.Contains("Health", System.StringComparison.OrdinalIgnoreCase)) healthText = txt;
                if (speedText == null && txt.name.Contains("Speed", System.StringComparison.OrdinalIgnoreCase)) speedText = txt;
                if (damageText == null && txt.name.Contains("Damage", System.StringComparison.OrdinalIgnoreCase)) damageText = txt;
                if (specialCDText == null && txt.name.Contains("Special", System.StringComparison.OrdinalIgnoreCase)) specialCDText = txt;
                if (comboText == null && txt.name.Contains("Combo", System.StringComparison.OrdinalIgnoreCase)) comboText = txt;
                if (coinsText == null && txt.name.Contains("Coin", System.StringComparison.OrdinalIgnoreCase)) coinsText = txt;
                if (playerTicketsText == null &&
                    (txt.name.Contains("PlayerTickets", System.StringComparison.OrdinalIgnoreCase) ||
                     txt.name.Contains("PlayerTikets", System.StringComparison.OrdinalIgnoreCase)))
                {
                    playerTicketsText = txt;
                }
                if (inventoryText == null && (txt.name.Contains("Inventory", System.StringComparison.OrdinalIgnoreCase) || txt.name.Contains("Item", System.StringComparison.OrdinalIgnoreCase))) inventoryText = txt;
            }
        }

        // Final forced update after finding all elements
        if (_playerHealth != null)
        {
            OnPlayerHealthChanged(_playerHealth.currentHealth, _playerHealth.maxHealth);
        }

        if (pausePanel == null) pausePanel = FindChildByName(transform, "PausePanel");
        if (pausePanel != null)
        {
            pausePanel.SetActive(false);
            SelectOnEnable pauseFirst = pausePanel.GetComponentInChildren<SelectOnEnable>(true);
            _pauseSelectionMode = MenuSelectionMode.Ensure(
                pausePanel, pauseFirst != null ? pauseFirst.FirstSelected : null);
        }

        if (eolCanvas == null) eolCanvas = FindChildByName(transform, "EoLCanvas");
        if (eolCanvas != null)
        {
            eolCanvas.SetActive(false);
        }

        if (deathCanvas == null) deathCanvas = FindChildByName(transform, "DeathCanvas");
        if (deathCanvas != null)
        {
            deathCanvas.SetActive(false);
        }

        InputPromptLabel.AddTo(specialPrompt, "Special", "<Gamepad>/buttonNorth");
        InputPromptLabel.AddTo(attackPrompt, "Attack", "<Gamepad>/buttonSouth");

        if (pauseAction != null)
        {
            pauseAction.action.Enable();
            pauseAction.action.performed += OnPausePressed;
        }

        if (_playerHealth != null)
        {
            OnPlayerHealthChanged(_playerHealth.currentHealth, _playerHealth.maxHealth);
        }

        // Initial visibility check
        RefreshHUDVisibility();
    }

    private GameObject FindChildByName(Transform root, string childName)
    {
        Transform[] trs = root.GetComponentsInChildren<Transform>(true);
        foreach (Transform t in trs)
        {
            if (t.name.Equals(childName, System.StringComparison.OrdinalIgnoreCase))
            {
                return t.gameObject;
            }
        }
        return null;
    }

    // Removed EnsureUIElementsExist method to allow designers to modify UI in Canvases

    // No longer raised on room clear: RoomDoorTransition walks the player out through the door instead.
    public void ShowEoLCanvas()
    {
        if (eolCanvas != null)
        {
            eolCanvas.SetActive(true);
        }
    }

    private void OnDestroy()
    {
        // A duplicate (the UI copy in a scene loaded again, e.g. back to the title) destroys itself in
        // Awake: it never subscribed, and disabling the shared pause action here would kill pausing.
        if (_instance != this) return;

        if (pauseAction != null)
        {
            pauseAction.action.performed -= OnPausePressed;
            pauseAction.action.Disable(); 
        }

        if (_playerHealth != null)
        {
            _playerHealth.OnHealthChanged.RemoveListener(OnPlayerHealthChanged);
        }

        settingsPresenter?.Dispose();
        settingsPresenter = null;
    }

    private void OnPausePressed(InputAction.CallbackContext context)
    {
        // The title screen has nothing to pause - there Esc is the menus' "back" (Cancel). A lobby in
        // the same scene has a player, so pausing keeps working there.
        if (SceneManager.GetActiveScene().name == "MainMenu" && GameObject.FindWithTag("Player") == null) return;

        // With the settings open, Esc is their Back (Cancel), not Resume.
        if (settingsOpen) return;

        // Esc is also the UI Cancel: in the shop it closes the shop (as B does), it doesn't pause over it.
        if (!_isPaused && ShopManager.Open != null && context.control != null && context.control.device is Keyboard)
        {
            ShopManager.Open.HideShopLogic();
            return;
        }

        if (_isPaused){
            Resume();
        }
        else{
            Pause();
        }
    }

    private void Update()
    {
        // Safety check: Ensure HUD stays hidden in non-gameplay scenes
        RefreshHUDVisibility();

        if (_isPaused)
        {
            KeepPauseFocus();
            return;
        }

        if (playerUICanvas != null && playerUICanvas.activeSelf)
        {
            UpdatePlayerUI();
        }
    }

    private void UpdatePlayerUI()
    {
        if (_playerHealth == null)
        {
            _playerFsm = FindFirstObjectByType<Player>();
            if (_playerFsm != null)
            {
                _playerHealth = _playerFsm.GetComponent<Health>();
                if (_playerHealth != null)
                {
                    _playerHealth.OnHealthChanged.AddListener(OnPlayerHealthChanged);
                    OnPlayerHealthChanged(_playerHealth.currentHealth, _playerHealth.maxHealth);
                }
            }
            
            _playerStats = FindFirstObjectByType<PlayerStatsManager>();
        }

        if (_playerStats == null)
        {
            _playerStats = PlayerStatsManager.Instance;
        }

        if (_playerFsm != null)
        {
            if (speedText != null)
            {
                speedText.text = $"Speed: {_playerFsm.speed:F1}";
            }

            if (damageText != null)
            {
                damageText.text = $"DMG: {_playerFsm.WeaponBaseDamage:F1}";
            }

            UpdateSpecialIndicator();

            if (comboText != null)
            {
                comboText.text = $"{_playerFsm.ComboStep}";
            }
        }

        if (_playerStats != null)
        {
            if (coinsText != null)
            {
                coinsText.text = $"{_playerStats.CurrentCoins} Buttons";
            }

            if (inventoryText != null)
            {
                string itemNames = "Items: ";
                if (_playerStats.InventoryItems.Count > 0)
                {
                    List<string> names = new List<string>();
                    foreach (var item in _playerStats.InventoryItems)
                    {
                        names.Add(item.powerUpName);
                    }
                    itemNames += string.Join(", ", names);
                }
                else
                {
                    itemNames += "None";
                }
                inventoryText.text = itemNames;
            }
        }

        if (playerTicketsText != null)
        {
            int savedTickets = Services.Save != null && Services.Save.HasActiveSlot
                ? Services.Save.Data.tickets
                : 0;
            int pendingTickets = Services.Run != null && Services.Run.IsActive
                ? Services.Run.PendingTickets
                : 0;
            playerTicketsText.text = $"Tickets: {savedTickets + pendingTickets}";
        }
    }

    // The D-pad's automatic navigation also finds the buttons behind the pause menu (the shop, the map
    // nodes), and A on one of them would buy or enter a room while paused. Bring focus back to the menu.
    private void KeepPauseFocus()
    {
        if (settingsOpen) return;

        EventSystem events = EventSystem.current;
        if (events == null || pausePanel == null || !pausePanel.activeInHierarchy) return;

        GameObject selected = events.currentSelectedGameObject;
        if (selected == null) return; // pointer mode may deliberately leave nothing highlighted

        if (selected.activeInHierarchy && selected.transform.IsChildOf(pausePanel.transform))
        {
            _lastPauseSelection = selected;
            return;
        }

        GameObject back = _lastPauseSelection != null && _lastPauseSelection.activeInHierarchy ? _lastPauseSelection : null;
        if (back == null)
        {
            foreach (Selectable selectable in pausePanel.GetComponentsInChildren<Selectable>())
            {
                if (selectable.IsInteractable()) { back = selectable.gameObject; break; }
            }
        }

        if (back != null) events.SetSelectedGameObject(back);
    }

    // GDD, HUD states: empty when just used, fills bottom to top, gold until used, one sound when ready.
    private void UpdateSpecialIndicator()
    {
        float remaining = _playerFsm.SpecialTimer;
        float total = _playerFsm.SpecialCooldown;
        bool cooling = remaining > 0f;

        if (cooldown != null)
        {
            cooldown.fillAmount = cooling && total > 0f ? 1f - Mathf.Clamp01(remaining / total) : 1f;
            cooldown.color = cooling ? specialCoolingColor : specialReadyColor;
        }

        if (specialCDText != null)
        {
            specialCDText.text = cooling ? $"{remaining:F1}s" : "READY";
        }

        if (_specialWasCooling && !cooling) Sfx.Play(SoundId.PlayerSpecialReady);

        _specialWasCooling = cooling;
    }

    public void StartGame()
    {
        // A new run replaces whatever was still on screen: a restart waiting after a death (a won boss
        // can be continued meanwhile, which would start two runs) or a pause menu opened during it.
        if (_restartAfterDeath != null)
        {
            StopCoroutine(_restartAfterDeath);
            _restartAfterDeath = null;
        }

        if (deathCanvas != null) deathCanvas.SetActive(false);
        if (_isPaused) Resume();

        Time.timeScale = 1f;
        _isPaused = false;
        Player.IsPaused = false;

        if (mainMenuCanvas != null) mainMenuCanvas.gameObject.SetActive(false);
        
        // Forcibly hide HUD before transition
        if (playerUICanvas != null) playerUICanvas.SetActive(false);

        // Reset stats if possible
        if (_playerStats == null) _playerStats = FindFirstObjectByType<PlayerStatsManager>();
        if (_playerStats != null) _playerStats.ResetAllThePlayerStats();
        
        RefreshHUDVisibility();
        Services.Run?.BeginRun(ActProgress.SelectedAct);
        SceneManager.LoadScene("_MapScene");
    }

    public void QuitGame()
    {
        Application.Quit();
    }

    public void Pause()
    {
        // The shop freezes the game and (on mouse) keeps clearing the UI selection every frame, so
        // pausing over it left the pause menu with no focused button. Close it before pausing.
        if (ShopManager.Open != null) ShopManager.Open.HideShopLogic();

        if (pausePanel != null){
            pausePanel.SetActive(true);
            if (_pauseSelectionMode != null) _pauseSelectionMode.enabled = true;
        }
        if (inGamePauseButton != null) inGamePauseButton.gameObject.SetActive(false);
        _lastPauseSelection = null;
        Time.timeScale = 0f;
        _isPaused = true;
        Player.IsPaused = _isPaused;
        SetPauseNoise(true);
    }

    private static void SetPauseNoise(bool on)
    {
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.SetPauseNoise(on);
        }
        else if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SetPauseNoise(on);
        }
    }

    public void Resume()
    {
        if (pausePanel != null){
            pausePanel.SetActive(false);
        }
        if (inGamePauseButton != null){
            inGamePauseButton.gameObject.SetActive(true);
        }
        
        Time.timeScale = 1f;
        _isPaused = false;
        Player.IsPaused = false;
        SetPauseNoise(false);

        // Resumed from outside (a room load) with the settings still open: put them away.
        if (settingsOpen && settingsView is ISettingsView view)
        {
            settingsOpen = false;
            view.Hide();
        }
        if (_pauseSelectionMode != null) _pauseSelectionMode.enabled = true;
    }

    /// <summary>Pause menu "Options": opens the settings menu over the pause menu. Back returns to it.</summary>
    public void OpenSettings()
    {
        if (settingsOpen || !(settingsView is ISettingsView view) || Services.Settings == null)
            return;

        settingsPresenter ??= new SettingsPresenter(view, Services.Settings);
        settingsOpen = true;
        if (_pauseSelectionMode != null) _pauseSelectionMode.enabled = false;
        EventSystem events = EventSystem.current;
        GameObject pressed = events != null ? events.currentSelectedGameObject : null;
        settingsPresenter.Open(() =>
        {
            settingsOpen = false;
            if (events != null && pressed != null && pressed.activeInHierarchy)
            {
                events.SetSelectedGameObject(pressed);
            }
            if (_pauseSelectionMode != null) _pauseSelectionMode.enabled = true;
        });
    }

    /// <summary>Pause menu "Main Menu": abandons the active run and returns to the title screen.</summary>
    public void ReturnToMainMenu()
    {
        if (Services.Flow != null)
        {
            Services.Flow.EnterMainMenu();
            return;
        }

        Resume();
        Time.timeScale = 1f;
        SceneManager.LoadScene("MainMenu");
    }

    public void ShowDeathScreen()
    {
        if (_instance != null && _instance != this)
        {
            _instance.ShowDeathScreen();
            return;
        }

        Services.Run?.EndRun(RunOutcome.Death);
        gameObject.SetActive(true); 
        if (deathCanvas != null) deathCanvas.gameObject.SetActive(true);
        if (_restartAfterDeath != null) StopCoroutine(_restartAfterDeath);
        _restartAfterDeath = StartCoroutine(StartGameWithDelay(2f));
    }

    private IEnumerator StartGameWithDelay(float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        _restartAfterDeath = null;
        StartGame();
    }
}
