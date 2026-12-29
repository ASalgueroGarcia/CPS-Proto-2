using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Act select poster (GDD > Interface > HUD > Poster). A full-screen overlay opened from an
/// ActPoster in the lobby or the shop - same screen either way, the room stays visible behind.
/// One choice only: pick an open act and the game goes straight to the run map.
/// Left / Right (or A / D) choose, E / Enter / South button begin, Esc / East button step back.
/// </summary>
public class ActSelectScreen : MonoBehaviour
{
    [SerializeField] private GameObject overlay;
    [Tooltip("One card per act, in act order (I, II, III).")]
    [SerializeField] private ActCard[] cards;

    private const string RunMapScene = "_MapScene";

    private int _cursor;
    private int _openedFrame;

    public static bool IsOpen { get; private set; }

    private void Awake()
    {
        overlay.SetActive(false);
        MenuPointerScope.Attach(overlay);
    }

    private void OnDisable()
    {
        if (IsOpen) Close();
    }

    public void Open()
    {
        if (IsOpen) return;

        IsOpen = true;
        _openedFrame = Time.frameCount;
        _cursor = ActProgress.IsUnlocked(ActProgress.SelectedAct) ? ActProgress.SelectedAct : 0;
        Player.IsPaused = true;
        MenuPointerScope.Attach(overlay);
        overlay.SetActive(true);
        Refresh();
    }

    public void Close()
    {
        IsOpen = false;
        Player.IsPaused = false;
        overlay.SetActive(false);
    }

    private void Update()
    {
        // The E press that opened the poster must not also confirm it.
        if (!IsOpen || Time.frameCount == _openedFrame) return;

        // The pause menu's Resume clears this flag while the poster is still up.
        Player.IsPaused = true;

        Keyboard keyboard = Keyboard.current;
        Gamepad gamepad = Gamepad.current;

        bool back = (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                    || (gamepad != null && gamepad.buttonEast.wasPressedThisFrame);
        if (back)
        {
            // UIManager leaves pause alone while the poster owns Esc, so closing never leaves a pause overlay.
            Close();
            return;
        }

        bool begin = (keyboard != null && (InteractKey.WasPressedThisFrame() || keyboard.enterKey.wasPressedThisFrame))
                     || (gamepad != null && gamepad.buttonSouth.wasPressedThisFrame);
        if (begin)
        {
            Begin();
            return;
        }

        if (LeftPressed(keyboard, gamepad)) MoveCursor(-1);
        else if (RightPressed(keyboard, gamepad)) MoveCursor(1);
    }

    private static bool LeftPressed(Keyboard keyboard, Gamepad gamepad) =>
        (keyboard != null && (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame))
        || (gamepad != null && (gamepad.dpad.left.wasPressedThisFrame || gamepad.leftStick.left.wasPressedThisFrame));

    private static bool RightPressed(Keyboard keyboard, Gamepad gamepad) =>
        (keyboard != null && (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame))
        || (gamepad != null && (gamepad.dpad.right.wasPressedThisFrame || gamepad.leftStick.right.wasPressedThisFrame));

    /// <summary>Moves to the next open act in that direction; locked acts are skipped.</summary>
    private void MoveCursor(int direction)
    {
        for (int act = _cursor + direction; act >= 0 && act < cards.Length; act += direction)
        {
            if (!ActProgress.IsUnlocked(act)) continue;

            _cursor = act;
            Refresh();
            return;
        }
    }

    private void Begin()
    {
        ActProgress.SelectAct(_cursor);
        Close();

        // Same hub entry as picking a save slot (UIManager.StartGame when in the scene, run start otherwise).
        if (Services.Flow != null)
        {
            Services.Flow.EnterHub();
        }
        else if (UIManager.Instance != null)
        {
            UIManager.Instance.StartGame();
        }
        else
        {
            Services.Run?.BeginRun(ActProgress.SelectedAct);
            SceneManager.LoadScene(RunMapScene);
        }
    }

    private void Refresh()
    {
        for (int act = 0; act < cards.Length; act++)
        {
            cards[act].Show(StateOf(act), ActProgress.GetScenesCleared(act), ActProgress.ScenesPerAct,
                ActProgress.GetSceneToPlay(act));
        }
    }

    private ActCard.State StateOf(int act)
    {
        if (!ActProgress.IsUnlocked(act)) return ActCard.State.Locked;
        if (act == _cursor) return ActCard.State.Selected;
        return ActProgress.IsFinished(act) ? ActCard.State.Finished : ActCard.State.Available;
    }
}
