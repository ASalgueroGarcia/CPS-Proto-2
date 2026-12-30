using UnityEngine;
using UnityEngine.InputSystem;

// SCRIPT FOR THE CHEST OF WHATEVER THAT CONTAIN THE POWERUPS.
public class ShopInteractable : MonoBehaviour
{
    [SerializeField] private ShopManager shopManager;
    [SerializeField] private string playerTag;
    [SerializeField] private GameObject EUI;

    private bool playerNear = false;
    private PlayerInputManager playerInput;

    // the merchant is done for this visit -> JUST 1 item per visit
    private bool canInteractWithMerch => shopManager != null&& !shopManager.IsShopOpen && !shopManager.BoughtThisVisit;
    private void Start()
    {
        if(shopManager == null){
            shopManager = FindFirstObjectByType<ShopManager>();
        }
        EUI.SetActive(false);
        InputPromptLabel.AddTo(EUI, "Interact", "<Gamepad>/buttonWest");
    }

    private void OnTriggerEnter(Collider other)
    {
        if(other.gameObject.CompareTag("Player"))
        {
            // Player -> near? -> active.
            playerNear = true;

        if (canInteractWithMerch){
            Player.InteractableInRange = true;
        }

        // E -> UI.
        if(EUI != null && canInteractWithMerch)
        {
            EUI.SetActive(true);
        }
        }
    }
    private void OnTriggerExit(Collider other)
    {
        if(other.gameObject.CompareTag("Player"))
        {
            playerNear = false;
            Player.InteractableInRange = false;
        }
        if (EUI != null){
            EUI.SetActive(false);
        }
    }

    private void OnDisable()
    {
        if (playerNear) Player.InteractableInRange = false;
    }

    private void Update()
    {
        if (!playerNear)return;

        if (shopManager.BoughtThisVisit)
        {
            if (EUI != null && EUI.activeSelf){
                EUI.SetActive(false);
            }
            
            Player.InteractableInRange = false;
            return;
        }

        if (InteractPressed() && canInteractWithMerch && !Player.IsPaused)
        {
            shopManager.OpenShop();

            if (EUI != null)
            {
                EUI.SetActive(false);
            }
        }
        if (EUI != null && !EUI.activeSelf && canInteractWithMerch)
        {
            EUI.SetActive(true);
        }
    }

    private static bool InteractPressed()
    {
        // The Interact action carries the player's preset and rebinds, so the press matches the
        // prompt. InteractKey stays as the keyboard fallback when the action is unavailable.
        InputAction interact = InputSystem.actions != null ? InputSystem.actions.FindAction("Player/Interact") : null;
        if (interact != null)
        {
            if (!interact.enabled) interact.Enable();
            if (interact.WasPressedThisFrame()) return true;
        }

        return InteractKey.WasPressedThisFrame();
    }
}
