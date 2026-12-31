using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class DialogueManager : MonoBehaviour
{
    public static DialogueManager Instance { get; private set; }

    public enum ConversationState
    {
        Inactive,
        Dropping, // Sign dropping (input disabled)
        Printing, // Printing text
        Waiting, // Waiting for player input
        Rising, // Sign rising (input disabled)
    }

    [Tooltip("How long the player must hold the skip input to skip the conversation.")]
    [SerializeField] private float skipHoldDuration = 1.5f;

    [Header("Animation Settings")]
    [Tooltip("If true, the DialogueManager will wait for animation callbacks to transition between states. If false, it will use a fallback duration.")]
    [SerializeField] private bool waitForAnimationCallbacks = true;
    [Tooltip("Fallback duration for sign drop/rise animations if waitForAnimationCallbacks is false.")]
    [SerializeField] private float fallbackAnimDuration = 0.5f;

    public event Action<DialogueEntry, string> OnLineStarted;
    public event Action OnCompleteLineInstantly; // Triggered when the player presses the input to complete the line instantly
    public event Action<float> OnSkipProgressChanged; // 0.0 to 1.0 for the progress of skipping
    public event Action OnConversationEnding; // Triggered when the conversation is ending (sign rising)
    public event Action OnConversationEnded; // Triggered when the conversation has ended (sign risen)
    public event Action OnConversationAborted; // Triggered when the conversation is cut short (its NPC or scene is gone): no animation
    public event Action<List<DialogueEntry>> OnChoicesPresented; // Triggered when choices are presented to the player
    public event Action<int> OnChoiceSelectionChanged; // Triggered when the player changes the selected choice
    public event Action<string> OnChoiceSelected; // Triggered when the player selects a choice (choiceId)

    public ConversationState CurrentState { get; private set; } = ConversationState.Inactive;

    private DialogueEntry _currentEntry;
    private int _selectedChoiceIndex = 0;
    private readonly List<DialogueEntry> _currentChoices = new List<DialogueEntry>();
    private readonly HashSet<Speaker> _droppedSpeakers = new HashSet<Speaker>();
    private bool _isHoldingSkip;
    private float _skipTimer;
    private bool _hasActiveChoices;
    private Coroutine _transitionCoroutine;
    private Action _onFinished;
    private Player _lockedPlayer;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void OnEnable() => SceneManager.sceneUnloaded += HandleSceneUnloaded;

    private void OnDisable() => SceneManager.sceneUnloaded -= HandleSceneUnloaded;

    // This object outlives the scenes, but the speakers do not.
    private void HandleSceneUnloaded(Scene scene) => AbortConversation();

    void Update()
    {
        if(!IsConversationActive) return;
        if(IsGamePaused) return;

        UpdateHoldSkip();
    }

    /// <summary>Starts a conversation. Returns whether it started.</summary>
    /// <param name="onFinished">Called once the signs are gone, also after a skip, but not if the conversation is aborted.</param>
    public bool StartConversation(string startLineID, Action onFinished = null)
    {
        if(IsConversationActive) return false;
        if(GameManager.Instance == null || !GameManager.Instance.CanTriggerDialogue) return false;

        DialogueEntry firstEntry = GameManager.Instance.DialogueDatabase.GetEntry(startLineID);
        if(firstEntry == null) return false;

        GameManager.Instance.SetGameState(GameState.Dialogue);
        LockPlayer();
        _onFinished = onFinished;

        _droppedSpeakers.Clear();
        _isHoldingSkip = false;
        _skipTimer = 0f;
        _hasActiveChoices = false;

        LoadLine(firstEntry);
        return true;
    }

    /// <summary>Drops the conversation at once, without animations or the finished callback.</summary>
    public void AbortConversation()
    {
        if(!IsConversationActive) return;

        if(_transitionCoroutine != null) StopCoroutine(_transitionCoroutine);
        OnSkipInputCanceled();
        _hasActiveChoices = false;
        _onFinished = null;
        CloseConversation();
        OnConversationAborted?.Invoke();
    }

    private void CloseConversation()
    {
        CurrentState = ConversationState.Inactive;
        _currentEntry = null;
        UnlockPlayer();

        if(GameManager.Instance == null) return;

        GameManager.Instance.SetGameState(GameState.Gameplay);
        GameManager.Instance.SaveSeenLines();
    }

    private void LockPlayer()
    {
        _lockedPlayer = GameManager.Instance.Player;
        if(_lockedPlayer == null) return;

        // Nothing of a swing or a run in progress may carry into the conversation.
        if(_lockedPlayer.Weapon != null) _lockedPlayer.Weapon.ResetCombo();
        _lockedPlayer.SwitchState(Player.PlayerState.Idle);
        if(_lockedPlayer.Locomotion != null) _lockedPlayer.Locomotion.ResetToIdle();
        _lockedPlayer.InputLocked = true;
    }

    private void UnlockPlayer()
    {
        if(_lockedPlayer != null) _lockedPlayer.InputLocked = false;
        _lockedPlayer = null;
    }

    private void LoadLine(DialogueEntry entry)
    {
        _currentEntry = entry;
        _hasActiveChoices = false;
        GameManager.Instance.DialogueSeenTracker.MarkAsSeen(entry.id);
        
        string localizedText = GameManager.Instance.DialogueDatabase.GetText(entry.id, GameManager.Instance.CurrentLanguage);

        bool needsDrop = _droppedSpeakers.Add(entry.speaker);

        OnLineStarted?.Invoke(entry, localizedText);

        if(needsDrop)
            EnterDroppingState();
        else
            EnterPrintingState();
    }

    private void EnterDroppingState()
    {
        CurrentState = ConversationState.Dropping;
        DialogueAudioEvents.TriggerBarkSignDrop();

        if (!waitForAnimationCallbacks)
            RestartTransitionTimer(fallbackAnimDuration, NotifySignLanded);
    }

    private void EnterPrintingState()
    {
        CurrentState = ConversationState.Printing;
        DialogueAudioEvents.TriggerNewLine(_currentEntry.speaker);
    }

    private void AdvanceToNextLine()
    {
        if(string.IsNullOrEmpty(_currentEntry.nextId))
        {
            BeginEndConversation();
            return;
        }

        if(_currentEntry.HasChoices)
        {
            string[] choiceIds = _currentEntry.nextId.Split('|');
            _currentChoices.Clear();

            foreach(string rawId in choiceIds)
            {
                string cleanId = rawId.Trim();
                DialogueEntry choiceEntry = GameManager.Instance.DialogueDatabase.GetEntry(cleanId);
                
                if(choiceEntry != null)
                    _currentChoices.Add(choiceEntry);
            }

            if(_currentChoices.Count > 0)
            {
                PresentChoices();
                return;
            }
        }
        
        DialogueEntry nextEntry = GameManager.Instance.DialogueDatabase.GetEntry(_currentEntry.nextId);
        if(nextEntry == null)
        {
            BeginEndConversation();
            return;
        }

        LoadLine(nextEntry);
    }

    private void PresentChoices()
    {
        _hasActiveChoices = true;
        _selectedChoiceIndex = 0;

        OnSkipInputCanceled(); // Cancel any skip input when choices are presented

        bool needsDrop = _droppedSpeakers.Add(Speaker.Sarah);
        OnChoicesPresented?.Invoke(_currentChoices);
        OnChoiceSelectionChanged?.Invoke(_selectedChoiceIndex);

        if(needsDrop)
            EnterDroppingState();
        else
            CurrentState = ConversationState.Waiting;
    }

    private void BeginEndConversation()
    {
        if(CurrentState == ConversationState.Rising || CurrentState == ConversationState.Inactive) return;

        CurrentState = ConversationState.Rising;
        _isHoldingSkip = false;
        _skipTimer = 0f;
        OnSkipProgressChanged?.Invoke(0f);

        DialogueAudioEvents.TriggerBarkSignRise();
        OnConversationEnding?.Invoke();

        if (!waitForAnimationCallbacks)
            RestartTransitionTimer(fallbackAnimDuration, NotifySignsRisen);
    }

    public void NotifyTextFinishedPrinting()
    {
        if(CurrentState != ConversationState.Printing) return;
        CurrentState = ConversationState.Waiting;
    }

    public void NotifySignLanded()
    {
        if (CurrentState != ConversationState.Dropping) return;

        if (_hasActiveChoices)
            CurrentState = ConversationState.Waiting;
        else
            EnterPrintingState();
    }

    public void NotifySignsRisen()
    {
        if(CurrentState != ConversationState.Rising) return;

        Action onFinished = _onFinished;
        _onFinished = null;
        CloseConversation();

        OnConversationEnded?.Invoke();
        onFinished?.Invoke();
    }
    
    public void OnAdvanceInput()
    {
        if(!IsConversationActive || IsGamePaused) return;
        if(_hasActiveChoices) return;

        switch (CurrentState)
        {
            case ConversationState.Dropping:
            case ConversationState.Rising:
                // Ignore input while the sign is dropping or rising
                break;
            case ConversationState.Printing:
                // Complete the line instantly
                CurrentState = ConversationState.Waiting; // Move to waiting state after completing the line
                OnCompleteLineInstantly?.Invoke();
                break;
            case ConversationState.Waiting:
                AdvanceToNextLine();
                break;
        }

    }

    public void OnSkipInputStarted()
    {
        if(!IsConversationActive || _hasActiveChoices) return;
        if(CurrentState == ConversationState.Rising) return;
        _isHoldingSkip = true;
    }

    public void OnSkipInputCanceled()
    {
        _isHoldingSkip = false;
        _skipTimer = 0f;
        OnSkipProgressChanged?.Invoke(0f);
    }

    /// <summary>
    /// Handles navigation input for choice selection.
    /// </summary>
    /// <param name="direction"> The direction to navigate (1 for next, -1 for previous).</param>
    public void OnNavigationChoiceInput(int direction)
    {
        if (!IsConversationActive || !_hasActiveChoices) return;
        if (CurrentState == ConversationState.Dropping || CurrentState == ConversationState.Rising) return;
        if (IsGamePaused) return;

        int count = _currentChoices.Count;
        if (count == 0) return;

        int newIndex = (_selectedChoiceIndex + direction + count) % count;
        
        if(newIndex != _selectedChoiceIndex)
        {
            _selectedChoiceIndex = newIndex;
            DialogueAudioEvents.TriggerChoiceMoved();
            OnChoiceSelectionChanged?.Invoke(_selectedChoiceIndex);
        }
    }

    public void SetSelectedChoiceIndex(int index)
    {
        if (!IsConversationActive || !_hasActiveChoices || IsGamePaused) return;
        if (CurrentState == ConversationState.Dropping || CurrentState == ConversationState.Rising) return;
        if (index < 0 || index >= _currentChoices.Count || index == _selectedChoiceIndex) return;

        _selectedChoiceIndex = index;
        DialogueAudioEvents.TriggerChoiceMoved();
        OnChoiceSelectionChanged?.Invoke(_selectedChoiceIndex);
    }

    public void OnConfirmChoiceInput()
    {
        if (!IsConversationActive || !_hasActiveChoices) return;
        if (CurrentState == ConversationState.Dropping || CurrentState == ConversationState.Rising) return;
        if (IsGamePaused) return;

        DialogueEntry chosen = _currentChoices[_selectedChoiceIndex];
        _hasActiveChoices = false;
        _currentChoices.Clear();

        GameManager.Instance.DialogueSeenTracker.MarkAsSeen(chosen.id);
        DialogueAudioEvents.TriggerChoiceConfirmed();
        OnChoiceSelected?.Invoke(chosen.id);

        if (string.IsNullOrEmpty(chosen.nextId)) {
            BeginEndConversation();
            return;
        }

        DialogueEntry nextEntry = GameManager.Instance.DialogueDatabase.GetEntry(chosen.nextId);
        
        if (nextEntry == null) {
            BeginEndConversation();
            return;
        }

        LoadLine(nextEntry);
    }

    private void UpdateHoldSkip()
    {
        if(!_isHoldingSkip  || _hasActiveChoices || CurrentState == ConversationState.Rising)
        {
            if(_skipTimer > 0f)
            {
                _skipTimer = 0f;
                OnSkipProgressChanged?.Invoke(0f);
            }
            return;
        }

        _skipTimer += Time.deltaTime;
        float progress = Mathf.Clamp01(_skipTimer / skipHoldDuration); 
        OnSkipProgressChanged?.Invoke(progress);

        // While a sign drops, the skip waits for it to land.
        if(progress >= 1f && CurrentState != ConversationState.Dropping)
            ExecuteSkip();
    }

    private void ExecuteSkip()
    {
        OnSkipInputCanceled();

        DialogueEntry question = GameManager.Instance.DialogueSeenTracker.MarkChainAsSeenUntilChoice(_currentEntry.id, GameManager.Instance.DialogueDatabase);

        if(question == null)
        {
            BeginEndConversation();
            return;
        }

        // A choice is never skipped: the skip stops at the line that asks for it.
        CurrentState = ConversationState.Waiting;
        OnCompleteLineInstantly?.Invoke();

        if(question == _currentEntry)
            AdvanceToNextLine();
        else
            LoadLine(question);
    }

    public void SetChoicesActive(bool isActive)
    {
        _hasActiveChoices = isActive;
        if(isActive) OnSkipInputCanceled();
    }

    public void SelectChoice(string choiceId)
    {
        if(!IsConversationActive || !_hasActiveChoices) return;

        _hasActiveChoices = false;
        DialogueAudioEvents.TriggerChoiceConfirmed();

        if(string.IsNullOrEmpty(choiceId))
        {
            BeginEndConversation();
            return;
        }

        DialogueEntry choiceEntry = GameManager.Instance.DialogueDatabase.GetEntry(choiceId);

        if(choiceEntry == null)
        {
            BeginEndConversation();
            return;
        }

        LoadLine(choiceEntry);
    }

    private void RestartTransitionTimer(float delay, Action onComplete)
    {
        if (_transitionCoroutine != null) StopCoroutine(_transitionCoroutine);
        _transitionCoroutine = StartCoroutine(TransitionDelayRoutine(delay, onComplete));
    }

    private IEnumerator TransitionDelayRoutine(float delay, Action onComplete)
    {
        yield return new WaitForSeconds(delay);
        onComplete?.Invoke();
    }


    public bool IsConversationActive => CurrentState != ConversationState.Inactive;
    public bool HasActiveChoices => _hasActiveChoices;

    /// <summary>The pause menu or the shop is on screen.</summary>
    public static bool IsGamePaused =>
        Player.IsPaused || (GameManager.Instance != null && GameManager.Instance.CurrentGameState == GameState.Paused);
}
