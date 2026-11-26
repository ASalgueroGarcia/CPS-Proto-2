// SHOP-MANAGER -> NO SINGLETON IN CASE THERE ARE MORE STORES.
using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Collections;
using UnityEngine.Events;
using TMPro;

public class ShopManager : MonoBehaviour
{
    [Header("SHOP SETTINGS")]
    [SerializeField] private Button[] powerUpsButtons = new Button[3]; // Buttons of the powerUps -> add more in the array.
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

    [Header("SFX Settings")]
    [SerializeField] private AudioClip purchaseClip;
    [SerializeField] private AudioClip deniedPurchaseClip;
    private PlayerStatsManager _playerStatsManager;
    private readonly PowerUpData[] _currentPowerUps = new PowerUpData[3];
    public UnityEvent OnNotEnoughCoins;
    private CanvasGroup _canvasG;
    private RectTransform _panelRect;
    private Coroutine canvaCoroutine;
    private float noMoneyCanvaTime = 0.5f;
    public bool IsShopOpen = false;
    public bool newItemsRequired = true;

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
        if (newItemsRequired)
        {
            AddNewItems();
            newItemsRequired = false;
        }

        // Esto es lo que garantiza que el panel quede cerrado al arrancar.
        HideShopLogic();
    }

    public void OpenShop()
    {
        StopAllCoroutines();
        shopPanel.SetActive(true);
        IsShopOpen = true;

        if (newItemsRequired)
        {
            AddNewItems();
            newItemsRequired = false;
        }

        Time.timeScale = 0f;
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

        for(int i = 0; i < iRandom.Count; i++)
        {
            _currentPowerUps[i] = availablePowerUps[iRandom[i]];
            
            itemNameTexts[i].text = _currentPowerUps[i].powerUpName;
            itemDescriptionTexts[i].text = _currentPowerUps[i].powerUpDescription;
            itemPriceTexts[i].text = "$" + _currentPowerUps[i].price.ToString();
            powerUpImage[i].sprite = _currentPowerUps[i].powerUpIcon;
        }
        if (lobbyShop != null)
        {
            lobbyShop.RefreshPreview(_currentPowerUps);
        }
    }

    public void HideShopLogic()
    {
        StopAllCoroutines();
        shopPanel.SetActive(false);
        IsShopOpen = false;
        Time.timeScale = 1f;
    }

    public void PowerUpSelect(int l)
    {
        PowerUpData selectedPowerUp = _currentPowerUps[l];
        if (_playerStatsManager == null || selectedPowerUp == null) return; // empty slot: nothing happens.

        // 1. PAY FIRST. Not enough coins -> nothing is applied and the shop stays open.
        if (!_playerStatsManager.tryToBuy(selectedPowerUp.price))
        {
            if (SoundManager.Instance != null && deniedPurchaseClip != null)
            {
                SoundManager.Instance.PlaySound(deniedPurchaseClip);
            }

            noMoneyPopUp();
            OnNotEnoughCoins?.Invoke();
            return;
        }

        // 2. Paid -> sound + effect + close.
        if (SoundManager.Instance != null && purchaseClip != null)
        {
            SoundManager.Instance.PlaySound(purchaseClip);
        }
        _playerStatsManager.ApplyPowerUpEffect(selectedPowerUp);
        newItemsRequired = true;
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