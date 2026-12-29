using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

/// <summary>
/// Main and pause menus follow the device in use: the first button is selected by default for
/// keyboard / gamepad, moving the mouse selects only the hovered button (nothing over empty
/// space, even while the hovered button is the same one already selected), and the next
/// keyboard / gamepad input resumes from the last selected button.
/// </summary>
public class MenuSelectionModePlayModeTests
{
    private const string MainMenuPrefab = "Assets/_Game/Prefabs/UI/MainMenu.prefab";
    private const string UiPrefab = "Assets/_Game/Prefabs/UI/UI.prefab";

    private SaveService _previousSave;
    private SaveService _save;
    private SettingsService _previousSettings;
    private RunSession _previousRun;
    private IGameFlow _previousFlow;
    private InputSettings.BackgroundBehavior _background;
    private InputSettings.EditorInputBehaviorInPlayMode _editorBehavior;
    private Mouse _mouse;
    private Keyboard _keyboard;
    private Gamepad _gamepad;
    private GameObject _eventSystem;
    private GameObject _menu;
    private GameObject _ui;
    private string _folder;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        // Start from an empty scene: tests that load game scenes can leave HUD canvases behind
        // that would sit over the menu buttons in the shared test player.
        Scene clean = SceneManager.CreateScene("MenuSelectionTest-" + System.Guid.NewGuid());
        SceneManager.SetActiveScene(clean);
        var leftovers = new List<Scene>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (scene == clean || !scene.isLoaded || scene.name == "DontDestroyOnLoad") continue;
            if (scene.name.StartsWith("InitTestScene")) continue; // owned by the test runner; unloading it stalls PlayMode
            leftovers.Add(scene);
        }
        foreach (Scene scene in leftovers)
        {
            AsyncOperation unload = SceneManager.UnloadSceneAsync(scene);
            float deadline = Time.realtimeSinceStartup + 2f;
            while (unload != null && !unload.isDone && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }
        }
        _previousSave = Services.Save;
        _previousSettings = Services.Settings;
        _previousRun = Services.Run;
        _previousFlow = Services.Flow;
        _background = InputSystem.settings.backgroundBehavior;
        _editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;

        _folder = Path.GetFullPath("Logs/MenuSelection-" + System.Guid.NewGuid());
        var store = new JsonFileStore(_folder);
        var settings = new SettingsService(store);
        settings.Load();
        _save = new SaveService(store);
        Services.Install(_save, settings, new RunSession(_save));
        Services.RegisterFlow(new FakeFlow());

        if (EventSystem.current == null)
        {
            _eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }
        if (!EventSystem.current.TryGetComponent(out InputSystemUIInputModule module))
        {
            module = EventSystem.current.gameObject.AddComponent<InputSystemUIInputModule>();
        }
        module.AssignDefaultActions();

        _mouse = InputSystem.AddDevice<Mouse>();
        _keyboard = InputSystem.AddDevice<Keyboard>();
        _gamepad = InputSystem.AddDevice<Gamepad>();
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (UIManager.Instance != null) UIManager.Instance.Resume();
        Time.timeScale = 1f;
        if (_menu != null) Object.Destroy(_menu);
        if (_ui != null) Object.Destroy(_ui);
        if (_eventSystem != null) Object.Destroy(_eventSystem);
        if (_gamepad != null && _gamepad.added) InputSystem.RemoveDevice(_gamepad);
        if (_keyboard != null && _keyboard.added) InputSystem.RemoveDevice(_keyboard);
        if (_mouse != null && _mouse.added) InputSystem.RemoveDevice(_mouse);
        Services.Install(_previousSave, _previousSettings, _previousRun);
        Services.RegisterFlow(_previousFlow);
        InputSystem.settings.backgroundBehavior = _background;
        InputSystem.settings.editorInputBehaviorInPlayMode = _editorBehavior;
        yield return null;
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    [UnityTest]
    public IEnumerator MainMenu_MouseSelectsOnlyHovered_AndKeyboardResumesFromLastSelected()
    {
        _menu = InstantiatePrefab(MainMenuPrefab);
        yield return null;
        yield return null;

        yield return new WaitForSecondsRealtime(0.45f);

        Transform panel = _menu.transform.Find("MenuPanel");
        Transform play = panel.Find("PlayBtn");
        Transform settings = panel.Find("SettingsBtn");
        Transform exit = panel.Find("ExitBtn");
        Assert.AreSame(play.gameObject, EventSystem.current.currentSelectedGameObject,
            "The first option starts selected for keyboard / gamepad.");

        foreach (Selectable selectable in panel.GetComponentsInChildren<Selectable>(true))
        {
            Assert.AreEqual(selectable.colors.normalColor, selectable.colors.highlightedColor,
                selectable.name + " needs selection for hover, not a second highlight state.");
        }

        yield return TapKey(Key.UpArrow);
        Assert.AreSame(play.gameObject, EventSystem.current.currentSelectedGameObject,
            "The main menu does not wrap upward from the first button.");

        yield return MoveMouse(ScreenCenter(settings));
        Assert.AreSame(settings.gameObject, EventSystem.current.currentSelectedGameObject,
            "Mouse selects the hovered button.");
        Assert.IsFalse(MenuCursorMode.IsPointerHidden, "Moving the mouse brings the pointer back.");
        Assert.IsTrue(Cursor.visible);

        yield return MoveMouse(EmptyPoint());
        Assert.IsNull(EventSystem.current.currentSelectedGameObject,
            "Nothing stays selected when the mouse is over empty space.");
        yield return null;
        yield return null;
        Assert.IsNull(EventSystem.current.currentSelectedGameObject,
            "The selection guard must not light the old button back up while the mouse rests.");

        yield return TapKey(Key.Q);
        Assert.AreSame(settings.gameObject, EventSystem.current.currentSelectedGameObject,
            "Keyboard input resumes from the last selected button.");
        Assert.IsTrue(MenuCursorMode.IsPointerHidden, "Keyboard input hides the pointer in the main menu.");
        Assert.IsFalse(Cursor.visible);

        yield return MoveMouse(ScreenCenter(exit));
        Assert.AreSame(exit.gameObject, EventSystem.current.currentSelectedGameObject);
        Assert.IsFalse(MenuCursorMode.IsPointerHidden, "Moving the mouse shows the pointer again.");
        Assert.IsTrue(Cursor.visible);
        yield return MoveMouse(EmptyPoint());
        Assert.IsNull(EventSystem.current.currentSelectedGameObject);
        yield return TapKey(Key.UpArrow);
        Assert.AreSame(settings.gameObject, EventSystem.current.currentSelectedGameObject,
            "Arrow navigation starts from the last selected button (Exit up to Settings).");
        Assert.IsTrue(MenuCursorMode.IsPointerHidden, "Arrow navigation hides the pointer.");
        Assert.IsFalse(Cursor.visible);
        yield return TapKey(Key.DownArrow);
        Assert.AreSame(exit.gameObject, EventSystem.current.currentSelectedGameObject);
        yield return TapKey(Key.DownArrow);
        Assert.AreSame(exit.gameObject, EventSystem.current.currentSelectedGameObject,
            "The main menu does not wrap past Exit.");
    }

    [UnityTest]
    public IEnumerator PauseMenu_MouseSelectsOnlyHovered_AndKeyboardOrGamepadResumesFromLastSelected()
    {
        if (UIManager.Instance == null)
        {
            _ui = InstantiatePrefab(UiPrefab);
        }
        yield return null;
        yield return new WaitForSecondsRealtime(0.3f);

        UIManager.Instance.Pause();
        yield return new WaitForSecondsRealtime(1f);
        yield return null;

        Transform panel = UIManager.Instance.transform.Find("PausePanel");
        Assert.IsNotNull(panel);
        Transform resume = panel.Find("Panel/Signs/ButtonList/ResumeBtn");
        Transform mainMenu = panel.Find("Panel/Signs/ButtonList/MainMenuBtn");
        Transform options = panel.Find("Panel/Signs/ButtonList/OptionsBtn");
        Assert.IsNotNull(resume);
        Assert.IsNotNull(mainMenu);
        Assert.IsNotNull(options);
        Assert.AreSame(resume.gameObject, EventSystem.current.currentSelectedGameObject,
            "The pause menu starts on Resume.");

        foreach (Selectable selectable in panel.GetComponentsInChildren<Selectable>(true))
        {
            Assert.AreEqual(selectable.colors.normalColor, selectable.colors.highlightedColor,
                selectable.name + " needs selection for hover, not a second highlight state.");
        }

        yield return MoveMouse(ScreenCenter(options));
        Assert.AreSame(options.gameObject, EventSystem.current.currentSelectedGameObject,
            "Mouse selects the hovered pause button.");
        Assert.IsFalse(MenuCursorMode.IsPointerHidden);
        Assert.IsTrue(Cursor.visible);

        yield return MoveMouse(EmptyPoint());
        Assert.IsNull(EventSystem.current.currentSelectedGameObject,
            "Nothing stays selected when the mouse is over empty space in pause.");
        yield return null;
        yield return null;
        Assert.IsNull(EventSystem.current.currentSelectedGameObject,
            "Selection guard must not reselect while the mouse rests on empty space.");

        yield return TapKey(Key.Q);
        Assert.AreSame(options.gameObject, EventSystem.current.currentSelectedGameObject,
            "Keyboard input resumes from the last selected pause button.");
        Assert.IsTrue(MenuCursorMode.IsPointerHidden, "Keyboard input hides the pointer in pause.");
        Assert.IsFalse(Cursor.visible);
        yield return TapKey(Key.DownArrow);
        Assert.AreSame(mainMenu.gameObject, EventSystem.current.currentSelectedGameObject,
            "Arrow navigation starts from the last selected pause button (Options down to Main Menu).");

        yield return MoveMouse(ScreenCenter(resume));
        Assert.AreSame(resume.gameObject, EventSystem.current.currentSelectedGameObject);
        Assert.IsFalse(MenuCursorMode.IsPointerHidden, "Moving the mouse shows the pointer in pause.");
        Assert.IsTrue(Cursor.visible);
        yield return MoveMouse(EmptyPoint());
        Assert.IsNull(EventSystem.current.currentSelectedGameObject);

        yield return TapButton(GamepadButton.North);
        Assert.AreSame(resume.gameObject, EventSystem.current.currentSelectedGameObject,
            "Gamepad input resumes from the last selected pause button.");
        Assert.IsTrue(MenuCursorMode.IsPointerHidden, "Gamepad input hides the pointer in pause.");
        Assert.IsFalse(Cursor.visible);
        yield return TapButton(GamepadButton.DpadDown);
        Assert.AreSame(options.gameObject, EventSystem.current.currentSelectedGameObject,
            "D-pad navigation starts from the last selected pause button (Resume down to Options).");
        yield return TapButton(GamepadButton.DpadDown);
        Assert.AreSame(mainMenu.gameObject, EventSystem.current.currentSelectedGameObject,
            "D-pad down moves from Options to Main Menu.");
        yield return TapButton(GamepadButton.DpadDown);
        Assert.AreSame(resume.gameObject, EventSystem.current.currentSelectedGameObject,
            "D-pad down wraps from Main Menu to Resume.");
        yield return TapKey(Key.UpArrow);
        Assert.AreSame(mainMenu.gameObject, EventSystem.current.currentSelectedGameObject,
            "Arrow up wraps from Resume to Main Menu.");
        yield return TapKey(Key.DownArrow);
        Assert.AreSame(resume.gameObject, EventSystem.current.currentSelectedGameObject,
            "Arrow down wraps from Main Menu to Resume.");
    }

    [UnityTest]
    public IEnumerator SlotSelect_HoveringErase_ThenGamepadSelectingAnother_ClearsHoverAndHidesPointer()
    {
        _save.SelectSlot(2, "Pantalone");
        _save.Save();
        _save.SelectSlot(0, "Arlecchino");
        _save.Save();
        _save.SelectSlot(2);

        _menu = InstantiatePrefab(MainMenuPrefab);
        yield return null;
        yield return null;
        yield return new WaitForSecondsRealtime(0.45f);

        _menu.transform.Find("MenuPanel/PlayBtn").GetComponent<Button>().onClick.Invoke();
        yield return new WaitForSecondsRealtime(0.45f);

        Transform slot1 = _menu.transform.Find("SlotSelectPanel/Window/Slots/Slot1");
        Transform slot3 = _menu.transform.Find("SlotSelectPanel/Window/Slots/Slot3");
        Button delete1 = slot1.Find("DeleteBtn").GetComponent<Button>();
        Button delete3 = slot3.Find("DeleteBtn").GetComponent<Button>();
        Assert.IsNotNull(delete1);
        Assert.IsNotNull(delete3);

        yield return MoveMouse(ScreenCenter(delete1.transform));
        yield return new WaitForSecondsRealtime(0.15f);
        Assert.Greater(ColorOf(delete1), 0.95f, "The hovered hold-to-erase control highlights under the mouse.");
        Assert.IsFalse(MenuCursorMode.IsPointerHidden);

        EventSystem.current.SetSelectedGameObject(delete3.gameObject);
        yield return null;
        yield return null;

        yield return TapButton(GamepadButton.North);
        yield return new WaitForSecondsRealtime(0.15f);

        Assert.IsTrue(MenuCursorMode.IsPointerHidden, "Gamepad input hides the pointer on the slot screen.");
        Assert.IsFalse(Cursor.visible);
        Assert.AreSame(delete3.gameObject, EventSystem.current.currentSelectedGameObject);
        Assert.Greater(ColorOf(delete3), 0.95f, "The gamepad-selected erase control stays highlighted.");
        Assert.Less(ColorOf(delete1), 0.9f, "The previously hovered erase control stops being highlighted.");

        yield return MoveMouse(EmptyPoint());
        yield return MoveMouse(ScreenCenter(delete1.transform));
        yield return new WaitForSecondsRealtime(0.15f);
        Assert.IsFalse(MenuCursorMode.IsPointerHidden, "Moving the mouse shows the pointer again.");
        Assert.IsTrue(Cursor.visible);
        Assert.Greater(ColorOf(delete1), 0.95f, "Hover returns to the control under the pointer.");
    }

    private static float ColorOf(Button button) =>
        button.targetGraphic != null ? button.targetGraphic.canvasRenderer.GetColor().maxColorComponent : 0f;

    [UnityTest]
    public IEnumerator PauseOptions_BackFromSettings_ReturnsFocusToOptions_AndLeavesPauseOpen()
    {
        if (UIManager.Instance == null)
        {
            _ui = InstantiatePrefab(UiPrefab);
        }
        yield return null;
        yield return new WaitForSecondsRealtime(0.3f);

        UIManager.Instance.Pause();
        yield return new WaitForSecondsRealtime(0.6f);

        Transform panel = UIManager.Instance.transform.Find("PausePanel");
        Transform options = panel.Find("Panel/Signs/ButtonList/OptionsBtn");
        Assert.IsNotNull(options);

        EventSystem.current.SetSelectedGameObject(options.gameObject);
        yield return null;
        UIManager.Instance.OpenSettings();
        yield return new WaitForSecondsRealtime(0.4f);
        Assert.IsTrue(UIManager.Instance.IsSettingsOpen, "Options opens settings over pause.");

        SettingsCanvasView settings = UIManager.Instance.GetComponentInChildren<SettingsCanvasView>(true);
        Assert.IsNotNull(settings);
        settings.Back();
        yield return new WaitForSecondsRealtime(0.6f);
        yield return null;

        Assert.IsFalse(UIManager.Instance.IsSettingsOpen, "Back closes settings.");
        Assert.IsTrue(UIManager.Instance.IsPaused, "Pause stays open behind settings.");
        Assert.AreSame(options.gameObject, EventSystem.current.currentSelectedGameObject,
            "Back returns focus to the Options button that opened settings.");

        Transform mainMenu = panel.Find("Panel/Signs/ButtonList/MainMenuBtn");
        EventSystem.current.SetSelectedGameObject(null);
        yield return TapKey(Key.DownArrow);
        Assert.AreSame(mainMenu.gameObject, EventSystem.current.currentSelectedGameObject,
            "Keyboard navigation still moves inside pause after settings closed.");

        UIManager.Instance.Resume();
    }

    [UnityTest]
    public IEnumerator SubScreen_AfterPointerClearsSelection_KeyboardRestoresLastControl()
    {
        _menu = InstantiatePrefab(MainMenuPrefab);
        yield return null;
        yield return null;
        yield return new WaitForSecondsRealtime(0.45f);

        _menu.transform.Find("MenuPanel/PlayBtn").GetComponent<Button>().onClick.Invoke();
        yield return new WaitForSecondsRealtime(0.3f);

        GameObject lastSelected = EventSystem.current.currentSelectedGameObject;
        Assert.IsNotNull(lastSelected, "The slot screen selects a card on open.");

        EventSystem.current.SetSelectedGameObject(null);
        yield return null;
        yield return null;
        Assert.IsNull(EventSystem.current.currentSelectedGameObject,
            "A pointer click on empty space can leave the slot screen with nothing selected.");

        yield return TapKey(Key.Q);
        Assert.AreSame(lastSelected, EventSystem.current.currentSelectedGameObject,
            "The next keyboard/gamepad input restores focus on screens without MenuSelectionMode.");
    }

    private static GameObject InstantiatePrefab(string path)
    {
        GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
        Assert.IsNotNull(prefab, path);
        return Object.Instantiate(prefab);
    }

    private static Vector2 ScreenCenter(Transform target)
    {
        RectTransform rect = (RectTransform)target;
        return RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
    }

    private static Vector2 EmptyPoint()
    {
        return new Vector2(4f, 4f);
    }

    private IEnumerator MoveMouse(Vector2 position)
    {
        Vector2 previous = _mouse.position.ReadValue();
        InputSystem.QueueStateEvent(_mouse, new MouseState
        {
            position = position,
            delta = position - previous
        });
        yield return null;
        yield return null;
    }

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

    private class FakeFlow : IGameFlow
    {
        public void EnterHub() { }
        public void EnterMainMenu() { }
        public void Quit() { }
    }
}
