using System.Collections;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

/// <summary>
/// Act select screen on the real ActSelect prefab: open cursor, locked-act skipping, begin (act pick
/// + hub entry), Esc / East step back with no leftover pause overlay, and card states. Uses a
/// throwaway save folder and a FakeFlow, so it never touches real saves or loads scenes.
/// </summary>
public class ActSelectPlayModeTests
{
    private const string ActSelectPrefabPath = "Assets/_Game/Prefabs/UI/ActSelect.prefab";
    private const string UiPrefabPath = "Assets/_Game/Prefabs/UI/UI.prefab";

    private SaveService _save;
    private SettingsService _settings;
    private RunSession _run;
    private SaveService _previousSave;
    private SettingsService _previousSettings;
    private RunSession _previousRun;
    private IGameFlow _previousFlow;
    private InputSettings.BackgroundBehavior _background;
    private InputSettings.EditorInputBehaviorInPlayMode _editorBehavior;
    private FakeFlow _flow;
    private Keyboard _keyboard;
    private Gamepad _gamepad;
    private GameObject _eventSystem;
    private GameObject _actRoot;
    private GameObject _ui;
    private ActSelectScreen _screen;
    private ActCard[] _cards;
    private string _folder;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        _previousSave = Services.Save;
        _previousSettings = Services.Settings;
        _previousRun = Services.Run;
        _previousFlow = Services.Flow;
        _background = InputSystem.settings.backgroundBehavior;
        _editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;

        _folder = Path.GetFullPath("Logs/ActSelectTests-" + System.Guid.NewGuid());
        var store = new JsonFileStore(_folder);
        _settings = new SettingsService(store);
        _settings.Load();
        _save = new SaveService(store);
        _run = new RunSession(_save);
        Services.Install(_save, _settings, _run);
        _flow = new FakeFlow();
        Services.RegisterFlow(_flow);
        ActProgress.ResetAll();
        Player.IsPaused = false;
        Time.timeScale = 1f;

        if (EventSystem.current == null)
        {
            _eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }
        if (EventSystem.current.TryGetComponent(out InputSystemUIInputModule module))
        {
            module.AssignDefaultActions();
        }

        _keyboard = InputSystem.AddDevice<Keyboard>();
        _gamepad = InputSystem.AddDevice<Gamepad>();

        GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(ActSelectPrefabPath);
        Assert.IsNotNull(prefab, ActSelectPrefabPath);
        _actRoot = Object.Instantiate(prefab);
        _screen = _actRoot.GetComponent<ActSelectScreen>();
        Assert.IsNotNull(_screen);

        UnityEditor.SerializedProperty cardsProp = new UnityEditor.SerializedObject(_screen).FindProperty("cards");
        _cards = new ActCard[cardsProp.arraySize];
        for (int i = 0; i < _cards.Length; i++)
        {
            _cards[i] = cardsProp.GetArrayElementAtIndex(i).objectReferenceValue as ActCard;
        }

        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (_screen != null) _screen.Close();
        if (UIManager.Instance != null) UIManager.Instance.Resume();
        Time.timeScale = 1f;
        Player.IsPaused = false;
        ActProgress.ResetAll();

        if (_actRoot != null) Object.Destroy(_actRoot);
        if (_ui != null) Object.Destroy(_ui);
        if (_eventSystem != null) Object.Destroy(_eventSystem);
        if (_keyboard != null && _keyboard.added) InputSystem.RemoveDevice(_keyboard);
        if (_gamepad != null && _gamepad.added) InputSystem.RemoveDevice(_gamepad);

        Services.Install(_previousSave, _previousSettings, _previousRun);
        Services.RegisterFlow(_previousFlow);
        InputSystem.settings.backgroundBehavior = _background;
        InputSystem.settings.editorInputBehaviorInPlayMode = _editorBehavior;

        yield return null;
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    [UnityTest]
    public IEnumerator Open_StartsOnUnlockedSelectedAct_AndPaintsCardStates()
    {
        _save.SelectSlot(0);
        _save.Data.scenesCleared[0] = 3; // Act I finished, Act II open, Act III locked.
        _save.Data.scenesCleared[1] = 1;
        ActProgress.SelectAct(1);

        _screen.Open();
        yield return null;

        Assert.IsTrue(ActSelectScreen.IsOpen);
        Assert.IsTrue(Player.IsPaused, "gameplay is paused while the poster is open");
        Assert.IsTrue(SelectedBorder(1).activeSelf, "cursor starts on ActProgress.SelectedAct (Act II)");
        Assert.IsFalse(SelectedBorder(0).activeSelf);
        Assert.IsTrue(LockedBand(2).activeSelf, "Act III is locked");
        Assert.IsFalse(CueStrip(2).activeSelf, "locked act has no cue strip");
        Assert.AreEqual("TAKE YOUR SEAT    E", CueLabel(1).text);
        Assert.AreEqual("SCENE 2 OF 3", SceneLabel(1).text);

        _screen.Close();
        Assert.IsFalse(ActSelectScreen.IsOpen);
        Assert.IsFalse(Player.IsPaused, "closing unpauses the player");
    }

    [UnityTest]
    public IEnumerator LockedActsAreSkipped_AndBeginPicksActAndEntersHubOnce()
    {
        _save.SelectSlot(0);
        _screen.Open();
        yield return null;

        Assert.IsTrue(SelectedBorder(0).activeSelf, "fresh save starts on Act I");
        yield return TapKey(Key.RightArrow);
        Assert.IsTrue(SelectedBorder(0).activeSelf, "Right skips nothing open: Act II is locked so cursor stays on Act I");

        _screen.Close();
        _save.Data.scenesCleared[0] = 3; // now Act II opens
        _screen.Open();
        yield return null;
        Assert.IsTrue(SelectedBorder(1).activeSelf, "default act after Act I is finished is Act II");

        yield return TapKey(Key.A);
        Assert.IsTrue(SelectedBorder(0).activeSelf, "A moves left to Act I (Finished, still selectable)");
        Assert.AreEqual("PLAY AGAIN    E", CueLabel(0).text);

        EventSystem.current.SetSelectedGameObject(null);
        yield return TapKey(Key.Enter);
        Assert.IsFalse(ActSelectScreen.IsOpen, "Enter begins the chosen act");
        Assert.IsFalse(Player.IsPaused);
        Assert.AreEqual(0, ActProgress.SelectedAct, "picking finished Act I replays it");
        Assert.AreEqual(1, _flow.EnterHubCalls, "begin goes through IGameFlow.EnterHub once");
    }

    [UnityTest]
    public IEnumerator EscStepsBack_WithoutLeavingPauseOverlay_OrFreezingTime()
    {
        if (UIManager.Instance == null)
        {
            GameObject uiPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(UiPrefabPath);
            _ui = Object.Instantiate(uiPrefab);
        }
        yield return null;
        yield return null;

        _save.SelectSlot(0);
        _screen.Open();
        yield return null;
        Assert.IsTrue(ActSelectScreen.IsOpen);

        yield return TapKey(Key.Escape);

        Assert.IsFalse(ActSelectScreen.IsOpen, "Esc closes the poster");
        Assert.IsFalse(Player.IsPaused, "Esc unpauses the player");
        Assert.AreEqual(1f, Time.timeScale, "Esc does not leave time frozen");
        Assert.IsFalse(UIManager.Instance.IsPaused, "Esc does not leave UIManager paused");
        Transform pausePanel = UIManager.Instance.transform.Find("PausePanel");
        Assert.IsTrue(pausePanel == null || !pausePanel.gameObject.activeSelf, "no pause overlay left on screen");
        Assert.AreEqual(0, _flow.EnterHubCalls, "step back never starts a run");
    }

    [UnityTest]
    public IEnumerator GamepadDpadMovesCursor_AndEastStepsBackWithoutPicking()
    {
        _save.SelectSlot(0);
        _save.Data.scenesCleared[0] = 3;
        ActProgress.SelectAct(0);
        _screen.Open();
        yield return null;
        Assert.IsTrue(SelectedBorder(0).activeSelf);

        yield return TapButton(GamepadButton.DpadRight);
        Assert.IsTrue(SelectedBorder(1).activeSelf, "D-pad right moves to unlocked Act II");
        Assert.IsTrue(MenuCursorMode.IsPointerHidden, "Gamepad input hides the pointer on the act poster.");

        yield return TapButton(GamepadButton.East);
        Assert.IsFalse(ActSelectScreen.IsOpen, "East steps back");
        Assert.IsFalse(MenuCursorMode.IsPointerHidden, "Leaving the poster brings the pointer back.");
        Assert.IsFalse(Player.IsPaused);
        Assert.AreEqual(0, ActProgress.SelectedAct, "step back does not change ActProgress pick");
        Assert.AreEqual(0, _flow.EnterHubCalls);
    }

    [Test]
    public void ActCard_PaintsSelectedAvailableLockedAndFinishedCues()
    {
        _cards[0].Show(ActCard.State.Selected, 0, 3, 0);
        Assert.IsTrue(SelectedBorder(0).activeSelf);
        Assert.AreEqual("TAKE YOUR SEAT    E", CueLabel(0).text);

        _cards[1].Show(ActCard.State.Available, 1, 3, 1);
        Assert.IsFalse(SelectedBorder(1).activeSelf);
        Assert.IsFalse(LockedBand(1).activeSelf);
        Assert.AreEqual("SELECT    ←  →", CueLabel(1).text);
        Assert.AreEqual("SCENE 2 OF 3", SceneLabel(1).text);

        _cards[2].Show(ActCard.State.Locked, 0, 3, 0);
        Assert.IsTrue(LockedBand(2).activeSelf);
        Assert.IsFalse(CueStrip(2).activeSelf);

        _cards[0].Show(ActCard.State.Finished, 3, 3, 0);
        Assert.AreEqual("PLAY AGAIN    E", CueLabel(0).text);
        _cards[0].Show(ActCard.State.Selected, 3, 3, 0);
        Assert.AreEqual("PLAY AGAIN    E", CueLabel(0).text, "selected finished act offers PLAY AGAIN");
    }

    private GameObject SelectedBorder(int card) => Field<GameObject>(_cards[card], "selectedBorder");
    private GameObject LockedBand(int card) => Field<GameObject>(_cards[card], "lockedBand");
    private GameObject CueStrip(int card) => Field<GameObject>(_cards[card], "cueStrip");
    private TMP_Text CueLabel(int card) => Field<TMP_Text>(_cards[card], "cueLabel");
    private TMP_Text SceneLabel(int card) => Field<TMP_Text>(_cards[card], "sceneLabel");

    private static T Field<T>(object target, string name) where T : class =>
        (T)target.GetType().GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(target);

    private IEnumerator TapKey(Key key)
    {
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
        yield return null;
        yield return null;
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
        yield return null;
        yield return null;
    }

    private IEnumerator TapButton(GamepadButton button)
    {
        InputSystem.QueueStateEvent(_gamepad, new GamepadState(button));
        yield return null;
        yield return null;
        InputSystem.QueueStateEvent(_gamepad, new GamepadState());
        yield return null;
        yield return null;
    }

    private sealed class FakeFlow : IGameFlow
    {
        public int EnterHubCalls { get; private set; }
        public void EnterHub() => EnterHubCalls++;
        public void EnterMainMenu() { }
        public void Quit() { }
    }
}
