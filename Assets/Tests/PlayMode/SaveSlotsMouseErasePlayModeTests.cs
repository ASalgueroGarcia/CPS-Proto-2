using System.Collections;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.TestTools;
using UnityEngine.UI;

/// <summary>
/// Hold to erase with the real pointer pipeline: the erase confirmation becomes visible while the
/// button is held, and it must not re-flow the card and move the button out from under the cursor.
/// </summary>
public class SaveSlotsMouseErasePlayModeTests
{
    private const string PrefabPath = "Assets/_Game/Prefabs/UI/MainMenu.prefab";

    private SaveService _save;
    private SaveService _previousSave;
    private SettingsService _previousSettings;
    private RunSession _previousRun;
    private IGameFlow _previousFlow;
    private InputSettings.BackgroundBehavior _background;
    private InputSettings.EditorInputBehaviorInPlayMode _editorBehavior;
    private Mouse _mouse;
    private GameObject _eventSystem;
    private GameObject _menu;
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

        _folder = Path.GetFullPath("Logs/SaveMouseErase-" + System.Guid.NewGuid());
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

        _save.SelectSlot(2, "Pantalone");
        _save.Save();
        _save.Save(); // also leaves a .bak, like a save that has been written more than once

        GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Assert.IsNotNull(prefab, PrefabPath);
        _menu = Object.Instantiate(prefab);
        yield return null;
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (UIManager.Instance != null) UIManager.Instance.Resume();
        Time.timeScale = 1f;
        if (_menu != null) Object.Destroy(_menu);
        if (_eventSystem != null) Object.Destroy(_eventSystem);
        if (_mouse != null && _mouse.added) InputSystem.RemoveDevice(_mouse);
        Services.Install(_previousSave, _previousSettings, _previousRun);
        Services.RegisterFlow(_previousFlow);
        InputSystem.settings.backgroundBehavior = _background;
        InputSystem.settings.editorInputBehaviorInPlayMode = _editorBehavior;
        yield return null;
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    [UnityTest]
    public IEnumerator HoldingEraseOnASaveCard_WithTheMouse_ErasesIt()
    {
        _menu.transform.Find("MenuPanel/PlayBtn").GetComponent<Button>().onClick.Invoke();
        yield return new WaitForSecondsRealtime(0.5f);

        Transform slot3 = _menu.transform.Find("SlotSelectPanel/Window/Slots/Slot3");
        Transform delete = slot3.Find("DeleteBtn");
        RectTransform rect = delete.GetComponent<RectTransform>();
        Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));

        InputSystem.QueueStateEvent(_mouse, new MouseState { position = screen });
        yield return null;
        yield return null;
        InputSystem.QueueStateEvent(_mouse, new MouseState { position = screen }.WithButton(MouseButton.Left, true));
        yield return null;
        yield return null;

        for (float t = 0f; t < 2.5f && _save.Peek(2).Exists; t += Time.unscaledDeltaTime) yield return null;

        Assert.IsFalse(_save.Peek(2).Exists, "Holding erase with the mouse must erase the slot.");
        Assert.AreEqual("EMPTY", slot3.Find("PlayBtn/Label").GetComponent<TMP_Text>().text);

        InputSystem.QueueStateEvent(_mouse, new MouseState { position = screen });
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
