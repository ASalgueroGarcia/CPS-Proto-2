// SHOP-MANAGER -> NO SINGLETON IN CASE THERE ARE MORE STORES.
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Collections;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using TMPro;

public class ShopManager : MonoBehaviour
{
    [Header("SHOP SETTINGS")]
    [SerializeField] private Button[] powerUpsButtons = new Button[3]; // Buttons of the powerUps -> add more in the array.
    [SerializeField] private GameObject[] soldOutCards = new GameObject[3]; //sold out cards.
    [SerializeField] private Button exitButton; // If the player do not want to buy any item.
    [SerializeField] private GameObject shopPanel;
    [SerializeField] private ShopLobbyTablePreview lobbyShop;
    [SerializeField] private GameObject noMoneyCanva;

    [Header("UI ELEMENTS PER ITEM")]
    [SerializeField] private TextMeshProUGUI[] itemNameTexts = new TextMeshProUGUI[3];
    [SerializeField] private TextMeshProUGUI[] itemDescriptionTexts = new TextMeshProUGUI[3];
    [SerializeField] private TextMeshProUGUI[] itemPriceTexts = new TextMeshProUGUI[3];
    [SerializeField] private Image[] powerUpImage = new Image[3];
    [SerializeField] private List<PowerUpData> powerUpsA = new List<PowerUpData>();

    private PlayerStatsManager _playerStatsManager;
    private readonly PowerUpData[] _currentPowerUps = new PowerUpData[3];
    public UnityEvent OnNotEnoughCoins;
    private CanvasGroup _canvasG;
    private RectTransform _panelRect;
    private Coroutine canvaCoroutine;
    private float noMoneyCanvaTime = 0.5f;
    public bool IsShopOpen = false;
    public bool newItemsRequired = true;
    private bool mouseDetection = true;
    private bool playerBoughtItem = false;
    public bool BoughtThisVisit => playerBoughtItem;

    /// <summary>The shop on screen, if any: Esc closes it instead of opening the pause menu.</summary>
    public static ShopManager Open { get; private set; }


    private void Start()
    {
        // 1. Find the playerStatsManager.
        _playerStatsManager = PlayerStatsManager.Instance;
        _canvasG = shopPanel.GetComponent<CanvasGroup>();

        if (_canvasG == null)
        {
            _canvasG = shopPanel.AddComponent<CanvasGroup>();
        }
        _panelRect = shopPanel.GetComponent<RectTransform>();
        MenuPointerScope.Attach(shopPanel);

        if(noMoneyCanva != null)
        {
            noMoneyCanva.SetActive(false);
        }

        // 2. Conect the buttont to -> selectPower.
        for (int j = 0; j < powerUpsButtons.Length; j++)
        {
            int f = j;
            powerUpsButtons[j].onClick.AddListener(() => PowerUpSelect(f));
        }
        exitButton.onClick.AddListener(() => HideShopLogic());
        foreach (Selectable selectable in shopPanel.GetComponentsInChildren<Selectable>(true))
        {
            selectable.gameObject.AddComponent<CancelClosesShop>().Shop = this;
        }

        HideShopLogic();
    }

    private void Update()
    {
        if (!IsShopOpen) return;

        // The pause menu's Resume unfreezes everything while the shop is still up.
        if (Time.timeScale > 0f)
        {
            Time.timeScale = 0f;
            Player.IsPaused = true;
        }

        KeepFocus();
    }

    // Leaving the room from the pause menu destroys an open shop: it must not leave the map frozen.
    private void OnDisable()
    {
        if (IsShopOpen) HideShopLogic();
    }

    // A gamepad can only move from a selected control. A mouse click on the background clears the
    // selection, and so does the pause menu closing.
    private void KeepFocus()
    {
        EventSystem events = EventSystem.current;
        if (events == null){
            return;
        }
        if (Mouse.current != null && Mouse.current.delta.ReadValue() != Vector2.zero)
        {
            mouseDetection = true;
        }
        if (ControllerNavigation()){
            mouseDetection = false;
        }
        if (mouseDetection)
        {
            events.SetSelectedGameObject(null);
            return;
        }
        GameObject selected = events.currentSelectedGameObject;
        if (selected != null && selected.activeInHierarchy) return;

        Button first = powerUpsButtons.Length > 0 && powerUpsButtons[0] != null ? powerUpsButtons[0] : exitButton;
        events.SetSelectedGameObject(FirstActiveButton().gameObject);    
        }
    private Button FirstActiveButton()
    {
        foreach (Button item in powerUpsButtons)
        {
            if (item != null && item.gameObject.activeInHierarchy){
                return item;
            }
        }
        return exitButton;
    }
    private void UpdateUINav()
    {
        List<Button> availableB = new List<Button>();

        foreach (Button i in powerUpsButtons)
        {
            if (i != null && i.gameObject.activeSelf)
            {
                availableB.Add(i);
            }
        }

        for (int i = 0; i < availableB.Count; i++)
        {
            Navigation nav = availableB[i].navigation; // the current
            nav.mode = Navigation.Mode.Explicit; // to explicit mode -> hardcoded
            nav.selectOnLeft = availableB[(i + availableB.Count - 1) % availableB.Count]; // left
            nav.selectOnRight = availableB[(i + 1) % availableB.Count]; // rigtht -> next / last? -> to the first.
            nav.selectOnUp = null;
            nav.selectOnDown = exitButton;
            availableB[i].navigation = nav;
        }

        Navigation exitNav = exitButton.navigation;
        exitNav.mode = Navigation.Mode.Explicit;
        if (availableB.Count > 0)
        {
            exitNav.selectOnUp = availableB[0];
        }
        else
        {
            exitNav.selectOnUp = null;
        }
        exitButton.navigation = exitNav;
    }
    
    // for the stick,arrows... / CONTROLLER.
    private bool ControllerNavigation()
    {
        Gamepad padC = Gamepad.current;
        Keyboard kbC = Keyboard.current;

        // Mando: stick izquierdo o cruceta
        if (padC != null)
        {
            if(padC.leftStick.ReadValue().magnitude > 0.5f)return true;
            if (padC.dpad.ReadValue() != Vector2.zero)return true;
        }

        // Teclado: flechas
        if (kbC != null)
        {
            if (kbC.upArrowKey.wasPressedThisFrame) return true;
            if (kbC.downArrowKey.wasPressedThisFrame) return true;
            if (kbC.leftArrowKey.wasPressedThisFrame) return true;
            if (kbC.rightArrowKey.wasPressedThisFrame) return true;
        }
        return false;
    }

    /// <summary>The UI Cancel input (Esc, gamepad B) only reaches the selected control.</summary>
    private class CancelClosesShop : MonoBehaviour, ICancelHandler
    {
        public ShopManager Shop;

        public void OnCancel(BaseEventData eventData) => Shop.HideShopLogic();
    }
    
    public void OpenShop()
    {
        if(playerBoughtItem)return;

        StopAllCoroutines();
        MenuPointerScope.Attach(shopPanel);
        shopPanel.SetActive(true);
        IsShopOpen = true;

        if (newItemsRequired)
        {
            AddNewItems();
            newItemsRequired = false;
        }

        // The shop takes over the screen: the world freezes and the player stops acting.
        // Set here and not in AddNewItems: a reopen without new items has to pause too.
        Time.timeScale = 0f;
        Player.IsPaused = true;

        // The shop on screen, if any: Esc closes it instead of opening the pause menu.
        Open = this;
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        mouseDetection = !InputPromptLabel.UsingGamepad;
        KeepFocus();

        // The player is told the shop took over: no attack may carry into it.
        GameEvents.RaiseShopOpened();
    }

    private void AddNewItems(){

        //to check if the player has the item already ---
        List<PowerUpData> availablePowerUps = new List<PowerUpData>();
        foreach(PowerUpData p in powerUpsA)
        {
            if (!_playerStatsManager.InventoryItems.Contains(p))
            {
                availablePowerUps.Add(p);
            }
        }

        // Select 3 random items in the list.
        List<int> iRandom = new List<int>();

        while(iRandom.Count < availablePowerUps.Count && iRandom.Count < 3)
        {
            int indexR = UnityEngine.Random.Range(0, availablePowerUps.Count);  
            if(!iRandom.Contains(indexR)){
                iRandom.Add(indexR);
            }
        }

        for(int i = 0; i < _currentPowerUps.Length; i++)
        {
            bool h = i < iRandom.Count;
            powerUpsButtons[i].gameObject.SetActive(h);
            if(soldOutCards[i] != null)
            {
                soldOutCards[i].gameObject.SetActive(!h);
            }

            if (!h)
            {
                _currentPowerUps[i] = null;
                continue;
            }

            _currentPowerUps[i] = availablePowerUps[iRandom[i]];
            itemNameTexts[i].text = _currentPowerUps[i].powerUpName;
            itemDescriptionTexts[i].text = _currentPowerUps[i].powerUpDescription;
            itemPriceTexts[i].text = _currentPowerUps[i].price.ToString();
            powerUpImage[i].sprite = _currentPowerUps[i].powerUpIcon;
        }

        UpdateUINav();
    }

    public void HideShopLogic()
    {
        StopAllCoroutines();
        if (noMoneyCanva != null){
            noMoneyCanva.SetActive(false);
        }

        if (IsShopOpen) Player.IsPaused = false;
        if (Open == this) Open = null;
        if (shopPanel != null) shopPanel.SetActive(false);
        IsShopOpen = false;
        Time.timeScale = 1f;
    }

    public void PowerUpSelect(int l)
    {
        if(playerBoughtItem)return;
        PowerUpData selectedPowerUp = _currentPowerUps[l];
        if (_playerStatsManager == null || selectedPowerUp == null) return; // empty slot: nothing happens.

        // 1. PAY FIRST. Not enough coins -> nothing is applied and the shop stays open.
        if (!_playerStatsManager.tryToBuy(selectedPowerUp.price))
        {
            Sfx.Play(SoundId.ShopDenied);

            noMoneyPopUp();
            OnNotEnoughCoins?.Invoke();
            return;
        }

        // 2. Paid -> sound + effect + close.
        Sfx.Play(SoundId.ShopPurchase);
        _playerStatsManager.ApplyPowerUpEffect(selectedPowerUp);
        playerBoughtItem = true;
        GameEvents.RaisePowerUpPurchased();
        HideShopLogic();
    }

    private void noMoneyPopUp()
    {
        if(noMoneyCanva==null)return;
        if(canvaCoroutine != null)
        {
            StopCoroutine(canvaCoroutine);
        }
        noMoneyCanva.SetActive(true);
        canvaCoroutine = StartCoroutine(HideNoMoneyPopUp());

    }
    private IEnumerator HideNoMoneyPopUp()
    {
        yield return new WaitForSecondsRealtime(noMoneyCanvaTime);
        noMoneyCanva.SetActive(false);
        canvaCoroutine=null;
    } 
}