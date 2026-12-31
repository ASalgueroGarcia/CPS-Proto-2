using System;
using UnityEngine;
using System.Collections.Generic;

public class DialogueSpeaker : MonoBehaviour
{
    [Header("Speaker Settings")]
    [SerializeField] private Speaker speakerType;
    [SerializeField] private DialoguePool barkPool;
    [Tooltip("IDs of the dialogue entries that will be used as barks for this speaker. Empty for NPCs with only barks")]
    [SerializeField] private DialoguePool conversationBarkPool;


    [Header("Scene and Prefab References")]
    [SerializeField] private Transform barkDialoguePosition;
    [SerializeField] private Transform conversationPosition;
    [SerializeField] private BarkSignView barkSignViewPrefab;
    [SerializeField] private float playerDistanceThreshold = 5f;
    [SerializeField] private float barkHoldDuration = 4f;
    [SerializeField] private bool triggerOnProximity = true;
    
    private ShuffleBag<string> _barkBag = new ShuffleBag<string>();
    private ShuffleBag<string> _convBag = new ShuffleBag<string>();

    private BarkSignView _currentBarkInstance;
    private bool _isTalking;
    
    private bool _isRising = false;
    private bool _hasTrigeredThisVisit = false;
    
    private GameLanguage currentLanguage => GameManager.Instance.CurrentLanguage;
    private Transform player => GameManager.Instance.PlayerTransform;

    private void Start()
    {
        // Without the dialogue managers this NPC just stays quiet.
        if (GameManager.Instance == null)
        {
            enabled = false;
            return;
        }

        var tracker = GameManager.Instance.DialogueSeenTracker;

        if (barkPool != null && barkPool.linesIDs.Count != 0)
            RefillBag(_barkBag, barkPool.linesIDs, tracker);
            
        if(HasConversation)
            RefillBag(_convBag, conversationBarkPool.linesIDs, tracker);

        GameManager.Instance.OnRoomExited += InterruptBark;
        GameManager.Instance.OnCombatStarted += InterruptBark;
    }

    private void OnDestroy()
    {
        if(GameManager.Instance != null)
        {
            GameManager.Instance.OnRoomExited -= InterruptBark;
            GameManager.Instance.OnCombatStarted -= InterruptBark;
        }
    }

    // The NPC is gone (its room was unloaded): nothing of what it was saying may stay behind.
    private void OnDisable()
    {
        if(_currentBarkInstance != null) Destroy(_currentBarkInstance.gameObject);
        _currentBarkInstance = null;
        _isRising = false;

        if(_isTalking && DialogueManager.Instance != null) DialogueManager.Instance.AbortConversation();
        _isTalking = false;
    }

    private void Update()
    {
        if(!triggerOnProximity) return;

        bool playerInRange = IsPlayerInRange();
        
        if(playerInRange && _currentBarkInstance == null && !_hasTrigeredThisVisit)
            TriggerBark();

        if (!playerInRange)
        {
            _hasTrigeredThisVisit = false;

            if(_currentBarkInstance != null && !_isRising)
                InterruptBark();
        }

    }

    public void TriggerBark()
    {
        if (_currentBarkInstance != null || barkPool == null || barkPool.linesIDs.Count == 0) return;
        if (!GameManager.Instance.CanTriggerDialogue) return;
        
        _hasTrigeredThisVisit = true;
        _isRising = false;

        var seenTracker = GameManager.Instance.DialogueSeenTracker;

        if (_barkBag.Count == 0)
            RefillBag(_barkBag, barkPool.linesIDs, seenTracker);


        string nextId = _barkBag.GetNext();
        seenTracker.MarkAsSeen(nextId); 
        
        string lineText = GameManager.Instance.DialogueDatabase.GetText(nextId, currentLanguage);

        _currentBarkInstance = Instantiate(barkSignViewPrefab, barkDialoguePosition.position, Quaternion.identity);
        _currentBarkInstance.PlayBark(lineText, barkHoldDuration, () =>
        {
            _currentBarkInstance = null;
            _isRising = false;
        });
    }

    public void InterruptBark()
    {
        if(_currentBarkInstance == null || _isRising) return;

        _isRising = true;
        _currentBarkInstance.Rise(immediate: true, onFinished: () =>
        {
            _currentBarkInstance = null;
            _isRising = false;
        });
    }

    /// <summary>Starts this NPC's next conversation. Returns whether it started.</summary>
    /// <param name="onFinished">Called when the conversation ends, also after a skip.</param>
    public bool Interact(Action onFinished = null)
    {
        if(!HasConversation || DialogueManager.Instance == null) return false;
        if(GameManager.Instance == null || !GameManager.Instance.CanTriggerDialogue) return false;

        InterruptBark();

        var seenTracker = GameManager.Instance.DialogueSeenTracker;

        if (_convBag.Count == 0)
            RefillBag(_convBag, conversationBarkPool.linesIDs, seenTracker);

        string startId = _convBag.GetNext();

        if(conversationPosition != null)
            ConversationUIController.SetAnchor(speakerType, conversationPosition);

        _isTalking = DialogueManager.Instance.StartConversation(startId, () =>
        {
            _isTalking = false;
            onFinished?.Invoke();
        });
        return _isTalking;
    }

    private void RefillBag(ShuffleBag<string> bag, List<string> sourceIDs, DialogueSeenTracker seenTracker)
    {
        foreach (string id in sourceIDs)
            if(!seenTracker.HasSeen(id))
                bag.Add(id);
 
        if(bag.Count == 0)
            foreach (string id in sourceIDs)
                bag.Add(id);
    }

    private bool IsPlayerInRange()
    {
        return player != null && (player.position - transform.position).sqrMagnitude < playerDistanceThreshold * playerDistanceThreshold;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, playerDistanceThreshold);
    }

    public Speaker SpeakerType => speakerType;
    public bool HasConversation => conversationBarkPool != null && conversationBarkPool.linesIDs.Count > 0;
}

