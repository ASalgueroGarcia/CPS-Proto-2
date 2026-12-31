using UnityEngine;
using UnityEngine.InputSystem;

// THE MERCHANT'S CAMP: this trigger is the spot by the merchant, shopZone the spot where you buy.
public class ShopInteractable : MonoBehaviour
{
    [SerializeField] private ShopManager shopManager;
    [SerializeField] private string playerTag;
    [SerializeField] private GameObject EUI;

    [Header("Talking")]
    [Tooltip("Who talks. Empty: the DialogueSpeaker of this room, if it has one.")]
    [SerializeField] private DialogueSpeaker merchant;
    [Tooltip("Where the player buys once the merchant has talked. Empty: next to the merchant.")]
    [SerializeField] private Collider shopZone;
    [Tooltip("Where the prompt shows while the player is in the shop zone.")]
    [SerializeField] private Transform shopPrompt;

    private bool talkedThisVisit = false;
    private bool promptShown = false;
    private Collider merchantZone;
    private Transform player;
    private Vector3 merchantPromptPosition;

    // the merchant is done for this visit -> JUST 1 item per visit
    private bool ShopAvailable => shopManager != null && !shopManager.IsShopOpen && !shopManager.BoughtThisVisit;
    private bool CanTalk => merchant != null && merchant.HasConversation && DialogueManager.Instance != null;

    private void Start()
    {
        merchantZone = GetComponent<Collider>();
        if(shopManager == null){
            shopManager = FindFirstObjectByType<ShopManager>();
        }
        if(merchant == null){
            merchant = transform.root.GetComponentInChildren<DialogueSpeaker>();
        }

        if (EUI == null) return;
        merchantPromptPosition = EUI.transform.parent.position;
        EUI.SetActive(false);
        InputPromptLabel.AddTo(EUI, "Interact", "<Gamepad>/buttonWest");
    }

    private void OnDisable()
    {
        ShowPrompt(false, false);
    }

    private void Update()
    {
        bool playerNear = IsPlayerIn(merchantZone);
        bool nearShop = shopZone != null ? IsPlayerIn(shopZone) : playerNear;
        // Without a shop zone both share the merchant's spot, and buying comes first.
        bool nearMerchant = playerNear && (shopZone != null || !ShopAvailable);
        bool busy = Player.IsPaused || (DialogueManager.Instance != null && DialogueManager.Instance.IsConversationActive);

        MerchantAction action = busy
            ? MerchantAction.None
            : MerchantVisitRules.Resolve(nearMerchant, nearShop, CanTalk, talkedThisVisit, ShopAvailable);

        ShowPrompt(action != MerchantAction.None, nearShop && !playerNear);

        if (action == MerchantAction.None || !InteractPressed()) return;

        ShowPrompt(false, false);
        switch (action)
        {
            case MerchantAction.TalkThenShop:
                talkedThisVisit = true;
                // The room's exit waits for the shop, so it opens even if the talk could not start.
                if (!merchant.Interact(shopManager.OpenShop)) shopManager.OpenShop();
                break;
            case MerchantAction.Talk:
                talkedThisVisit = true;
                merchant.Interact();
                break;
            case MerchantAction.Shop:
                shopManager.OpenShop();
                break;
        }
    }

    // By position, not by trigger events: moving the player with its controller off (doors, pits)
    // never sends OnTriggerExit.
    private bool IsPlayerIn(Collider zone)
    {
        if (zone == null) return false;

        if (player == null)
        {
            Player found = FindFirstObjectByType<Player>();
            if (found == null) return false;
            player = found.transform;
        }

        // Only the floor position counts, whatever the height of the player's pivot.
        Vector3 point = player.position;
        point.y = zone.bounds.center.y;
        return (zone.ClosestPoint(point) - point).sqrMagnitude < 0.0001f;
    }

    private void ShowPrompt(bool show, bool atShop)
    {
        // Shared with other interactables: only touched while this one is, or was just, usable.
        if (show || promptShown) Player.InteractableInRange = show;
        promptShown = show;

        if (EUI == null) return;
        if (EUI.activeSelf != show) EUI.SetActive(show);
        if (show) EUI.transform.parent.position = atShop && shopPrompt != null ? shopPrompt.position : merchantPromptPosition;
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
