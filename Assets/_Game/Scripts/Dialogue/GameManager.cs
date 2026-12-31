using System;
using UnityEngine;

public enum GameState
{
    Gameplay,
    Combat,
    Dialogue,
    Paused,
}

public class GameManager : MonoBehaviour
{
    [Header("Global Dialogue Settings")]
    [SerializeField] private DialogueDatabase dialogueDatabase;
    [SerializeField] private GameLanguage currentLanguage = GameLanguage.EN;
    [SerializeField] private Transform player;

    public static GameManager Instance { get; private set; }

    public GameState CurrentGameState { get; private set; } = GameState.Gameplay;

    public event Action OnRoomExited;
    public event Action OnCombatStarted;
    public event Action<GameLanguage> OnLanguageChanged;
    public event Action<GameState> OnGameStateChanged;

    private GameState _stateBeforePause;
    private SaveService _save;

    private void Awake()
    {
        if(Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        DialogueSeenTracker = new DialogueSeenTracker();
    }

    private void Start()
    {
        if (Services.Save == null) return;

        _save = Services.Save;
        _save.ActiveSlotChanged += LoadSeenLines;
        LoadSeenLines(_save.ActiveSlot);
    }

    private void OnDestroy()
    {
        if (_save != null) _save.ActiveSlotChanged -= LoadSeenLines;
    }

    private void LoadSeenLines(int slot)
    {
        DialogueSeenTracker.ImportSeenIDs(_save.Data?.seenDialogueIds);
    }

    /// <summary>Writes the lines seen so far to the active save slot.</summary>
    public void SaveSeenLines()
    {
        if (_save == null || !_save.HasActiveSlot || _save.IsReadOnly) return;

        _save.Data.seenDialogueIds = DialogueSeenTracker.ExportSeenIDs();
        _save.Save();
    }

    public void SetGameState(GameState newState)
    {
        if(CurrentGameState == newState) return;
        CurrentGameState = newState;

        OnGameStateChanged?.Invoke(newState);

        if(newState == GameState.Combat)
            OnCombatStarted?.Invoke();
    }

    public void SetPauseState(bool isPaused)
    {
        if(isPaused && CurrentGameState != GameState.Paused)
        {
            _stateBeforePause = CurrentGameState;
            SetGameState(GameState.Paused);
        }
        else if(!isPaused && CurrentGameState == GameState.Paused)
        {
            SetGameState(_stateBeforePause);
        }
    }

    public void SetLanguage(GameLanguage newLanguage)
    {
        if(currentLanguage == newLanguage) return;

        currentLanguage = newLanguage;
        OnLanguageChanged?.Invoke(newLanguage);
    }

    public void SetPlayer(Player player)
    {
        this.player = player.transform;
    }

    
    public void NotifyRoomExited()
    {
        OnRoomExited?.Invoke();
    }

    public DialogueDatabase DialogueDatabase => dialogueDatabase;
    public GameLanguage CurrentLanguage => currentLanguage;
    public DialogueSeenTracker DialogueSeenTracker { get; private set; }
    public bool CanTriggerDialogue => CurrentGameState == GameState.Gameplay && !global::Player.IsPaused;
    public Player Player => PlayerTransform != null ? PlayerTransform.GetComponent<Player>() : null;

    /// <summary>The player of the current scene. Every scene brings its own, so it is looked up again after a load.</summary>
    public Transform PlayerTransform
    {
        get
        {
            if (player == null)
            {
                Player found = FindFirstObjectByType<Player>();
                player = found != null ? found.transform : null;
            }

            return player;
        }
    }
}
