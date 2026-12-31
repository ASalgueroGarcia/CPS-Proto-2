using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using State = DialogueManager.ConversationState;

/// <summary>
/// Conversations in the real merchant room, driven with a keyboard: who the Interact key talks to,
/// what a skip leaves out, and that nothing stays locked when a conversation is cut short.
/// </summary>
public class DialoguePlayModeTests
{
    private const string ScenePath = "Assets/_Game/Scenes/SetScene.unity";
    private const string RoomPath = "Assets/_Game/Rooms/ShopPrefabMain.prefab";
    private const string ManagerPath = "Assets/_Game/Prefabs/Managers/Manager_Dialogue.prefab";

    private static readonly Vector3 ByTheMerchant = new Vector3(-0.4f, 0f, -2.8f);
    private static readonly Vector3 ByTheTent = new Vector3(3.2f, 0f, -4f);

    private SaveService _previousSave;
    private SettingsService _previousSettings;
    private RunSession _previousRun;
    private string _folder;
    private InputSettings.BackgroundBehavior _background;
    private InputSettings.EditorInputBehaviorInPlayMode _editorBehavior;
    private Keyboard _keyboard;
    private GameObject _room;
    private Player _player;
    private ShopManager _shop;

    private static DialogueManager Dialogue => DialogueManager.Instance;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        _previousSave = Services.Save;
        _previousSettings = Services.Settings;
        _previousRun = Services.Run;
        _folder = Path.GetFullPath("Logs/Dialogue-" + Guid.NewGuid());
        var store = new JsonFileStore(_folder);
        var settings = new SettingsService(store);
        settings.Load();
        var save = new SaveService(store);
        save.SelectSlot(0);
        Services.Install(save, settings, new RunSession(save));

        _background = InputSystem.settings.backgroundBehavior;
        _editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        _keyboard = InputSystem.AddDevice<Keyboard>();
        Player.IsPaused = false;

        // A manager of our own, so it reads this test's save.
        if (GameManager.Instance != null) Object.Destroy(GameManager.Instance.gameObject);
        yield return null;
        Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ManagerPath));

        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Additive));
        _room = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(RoomPath));
        _shop = _room.GetComponentInChildren<ShopManager>();
        _player = Object.FindFirstObjectByType<Player>();
        Assert.IsNotNull(_player);

        // The door walks the player in first.
        yield return Until(() => _player.InputLocked, "the entrance to start");
        yield return Until(() => !_player.InputLocked, "the entrance to end");
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (_shop != null) _shop.HideShopLogic();
        Time.timeScale = 1f;
        Player.IsPaused = false;
        Object.Destroy(_room);
        if (GameManager.Instance != null) Object.Destroy(GameManager.Instance.gameObject);
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);

        InputSystem.RemoveDevice(_keyboard);
        InputSystem.settings.backgroundBehavior = _background;
        InputSystem.settings.editorInputBehaviorInPlayMode = _editorBehavior;
        Services.Install(_previousSave, _previousSettings, _previousRun);
        yield return null;
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    [UnityTest]
    public IEnumerator TheFirstPress_TalksAndThenOpensTheShop_AfterThatThePlaceDecides()
    {
        yield return MoveTo(ByTheMerchant);
        yield return Tap(Key.E);
        Assert.IsTrue(Dialogue.IsConversationActive, "the first press greets");
        Assert.IsFalse(_shop.IsShopOpen);
        Assert.IsTrue(_player.InputLocked, "no walking or attacking while talking");

        yield return TalkToTheEnd();
        Assert.IsTrue(_shop.IsShopOpen, "the shop opens when the talk ends");
        Assert.IsFalse(_player.InputLocked);
        CollectionAssert.IsNotEmpty(Services.Save.Data.seenDialogueIds, "what was heard is saved");

        _shop.HideShopLogic();
        yield return Tap(Key.E);
        Assert.IsTrue(Dialogue.IsConversationActive, "by the merchant the next press talks again");
        yield return TalkToTheEnd();
        Assert.IsFalse(_shop.IsShopOpen, "and only talks");

        yield return MoveTo(ByTheTent);
        yield return Tap(Key.E);
        Assert.IsFalse(Dialogue.IsConversationActive);
        Assert.IsTrue(_shop.IsShopOpen, "by the tent the press buys");
    }

    [UnityTest]
    public IEnumerator HoldingSkip_StopsAtTheChoice_InsteadOfEndingTheConversation()
    {
        bool finished = false;
        Assert.IsTrue(Dialogue.StartConversation("CONV_ADVICE_01", () => finished = true));

        yield return Hold(Key.Tab);
        yield return Until(() => Dialogue.HasActiveChoices && Dialogue.CurrentState == State.Waiting, "the choices");
        yield return Release();
        Assert.IsFalse(finished);

        string chosen = null;
        Dialogue.OnChoiceSelected += id => chosen = id;
        yield return Tap(Key.S);
        yield return Tap(Key.E);
        Assert.AreEqual("CHOICE_ADVICE_EXIT", chosen, "down once and confirm picks the second option");

        yield return Hold(Key.Tab);
        yield return Until(() => finished, "the skip to end what is left");
        yield return Release();
    }

    [UnityTest]
    public IEnumerator WhenTheRoomGoesAway_TheConversationIsDropped_AndNothingStaysLocked()
    {
        yield return MoveTo(ByTheMerchant);
        yield return Tap(Key.E);
        Assert.IsTrue(Dialogue.IsConversationActive);

        Object.Destroy(_room);
        yield return null;
        yield return null;

        Assert.IsFalse(Dialogue.IsConversationActive);
        Assert.AreEqual(GameState.Gameplay, GameManager.Instance.CurrentGameState);
        Assert.IsFalse(_player.InputLocked);
        Assert.IsEmpty(Object.FindObjectsByType<ConversationSignView>(FindObjectsSortMode.None));
        Assert.IsTrue(Dialogue.StartConversation("CONV_LORE_01"), "the next conversation can start");
    }

    [UnityTest]
    public IEnumerator WhenEveryConversationWasHeard_TheMerchantRepeatsOne_NotABark()
    {
        foreach (string id in new[] { "CONV_SHOP_A_01", "CONV_KIOSK_A_01", "CONV_ADVICE_01", "CONV_LORE_01" })
            GameManager.Instance.DialogueSeenTracker.MarkAsSeen(id);

        // A new merchant, as in the next shop of the run.
        var merchant = Object.Instantiate(_room.GetComponentInChildren<DialogueSpeaker>(), _room.transform);
        yield return null;

        string first = null;
        Dialogue.OnLineStarted += (entry, _) => first ??= entry.id;
        merchant.Interact();

        StringAssert.StartsWith("CONV_", first);
    }

    [UnityTest]
    public IEnumerator Paused_TheConversationWaits()
    {
        Dialogue.StartConversation("CONV_LORE_01");
        yield return Until(() => Dialogue.CurrentState == State.Waiting, "the line to finish");
        string next = null;
        Dialogue.OnLineStarted += (entry, _) => next = entry.id;

        Player.IsPaused = true;
        yield return Tap(Key.E);
        Assert.IsNull(next, "a press over the pause menu is not for the conversation");

        Player.IsPaused = false;
        yield return Tap(Key.E);
        Assert.AreEqual("CONV_LORE_02", next);
    }

    // ---- helpers ------------------------------------------------------------------------------

    private IEnumerator TalkToTheEnd()
    {
        float limit = Time.realtimeSinceStartup + 40f;
        while (Dialogue.IsConversationActive)
        {
            Assert.Less(Time.realtimeSinceStartup, limit, "the conversation never ended, state " + Dialogue.CurrentState);
            if (Dialogue.CurrentState == State.Printing || Dialogue.CurrentState == State.Waiting) yield return Tap(Key.E);
            else yield return null;
        }

        yield return null;
    }

    private IEnumerator MoveTo(Vector3 floorPosition)
    {
        _player.controller.enabled = false;
        _player.transform.position = new Vector3(floorPosition.x, _player.transform.position.y, floorPosition.z);
        _player.controller.enabled = true;
        for (int i = 0; i < 3; i++) yield return new WaitForFixedUpdate();
        yield return null;
    }

    private IEnumerator Tap(Key key)
    {
        yield return Hold(key);
        yield return Release();
    }

    private IEnumerator Hold(Key key)
    {
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
        yield return null;
        yield return null;
    }

    private IEnumerator Release()
    {
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
        yield return null;
        yield return null;
    }

    private static IEnumerator Until(Func<bool> condition, string what)
    {
        float limit = Time.realtimeSinceStartup + 15f;
        while (!condition())
        {
            Assert.Less(Time.realtimeSinceStartup, limit, "timed out waiting for " + what);
            yield return null;
        }
    }
}
