using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

/// <summary>
/// The save slots screen on the real MainMenu prefab: card wording, the focused card's look and
/// strip, the naming card (suggested name, reroll, cancel, blank fallback) and hold to erase.
/// Runs against a throwaway save folder, never the player's saves.
/// </summary>
public class SaveSlotsMenuPlayModeTests
{
    private const string PrefabPath = "Assets/_Game/Prefabs/UI/MainMenu.prefab";
    private const string Slot1 = "SlotSelectPanel/Window/Slots/Slot1";
    private const string Slot3 = "SlotSelectPanel/Window/Slots/Slot3";
    private const string Naming = "NamingPanel";

    private SaveService _save;
    private SettingsService _settings;
    private RunSession _run;
    private SaveService _previousSave;
    private SettingsService _previousSettings;
    private RunSession _previousRun;
    private IGameFlow _previousFlow;
    private FakeFlow _flow;
    private GameObject _menu;
    private GameObject _eventSystem;
    private bool _createdEventSystem;
    private string _folder;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        _previousSave = Services.Save;
        _previousSettings = Services.Settings;
        _previousRun = Services.Run;
        _previousFlow = Services.Flow;

        // A throwaway folder: the test must never read or write the player's real saves.
        _folder = Path.GetFullPath("Logs/SaveSlotsMenu-" + Guid.NewGuid());
        var store = new JsonFileStore(_folder);
        _settings = new SettingsService(store);
        _settings.Load();
        _save = new SaveService(store);
        _run = new RunSession(_save);
        Services.Install(_save, _settings, _run);
        _flow = new FakeFlow();
        Services.RegisterFlow(_flow);

        if (EventSystem.current == null)
        {
            _eventSystem = new GameObject("EventSystem", typeof(EventSystem));
            _createdEventSystem = true;
        }

        yield return null;

#if UNITY_EDITOR
        GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Assert.IsNotNull(prefab, PrefabPath);
        _menu = UnityEngine.Object.Instantiate(prefab);
#endif
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        Services.Install(_previousSave, _previousSettings, _previousRun);
        Services.RegisterFlow(_previousFlow);
        if (_menu != null) UnityEngine.Object.Destroy(_menu);
        if (_createdEventSystem && _eventSystem != null) UnityEngine.Object.Destroy(_eventSystem);
        yield return null;
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    [UnityTest]
    public IEnumerator MainMenu_FirstButtonStartsSelected_AndIdleButtonsAreClearlyDimmer()
    {
        yield return null;
        Transform play = _menu.transform.Find("MenuPanel/PlayBtn");
        Transform settings = _menu.transform.Find("MenuPanel/SettingsBtn");
        Assert.AreSame(play.gameObject, EventSystem.current.currentSelectedGameObject, "The first button starts focused.");
        Color idle = settings.GetComponent<Button>().colors.normalColor;
        Color focused = play.GetComponent<Button>().colors.selectedColor;
        Assert.Less(idle.maxColorComponent, 0.75f, "Idle buttons dim enough for the selected one to read as lit.");
        Assert.Greater(focused.maxColorComponent, idle.maxColorComponent + 0.25f, "The selected button is visibly brighter than idle ones.");
    }

    [UnityTest]
    public IEnumerator PlayButton_SaysNewGameOnFreshInstall_AndResumeOnceASlotExists()
    {
        yield return null;
        Assert.AreEqual("NEW GAME", TextAt("MenuPanel/PlayBtn/Label"), "No slot holds a save yet.");

        Click("MenuPanel/PlayBtn");
        yield return null;
        Click("SlotSelectPanel/Window/BackBtn");
        yield return null;

        _save.SelectSlot(0, "Pantalone");
        _save.Save();
        Click("MenuPanel/PlayBtn");
        yield return null;
        Click("SlotSelectPanel/Window/BackBtn");
        yield return null;

        Assert.AreEqual("RESUME", TextAt("MenuPanel/PlayBtn/Label"), "A slot holds a save now.");
    }

    [UnityTest]
    public IEnumerator TheSaveSlotsScreen_NamesATakesAndErasesThroughTheRealPrefab()
    {
        // A filled slot so the cards show a performer and a play time.
        _save.SelectSlot(2);
        _save.Data.performerName = "Pantalone";
        _save.Data.playTimeSeconds = 3900;
        _save.Save();

        Click("MenuPanel/PlayBtn");
        yield return null;

        Assert.AreEqual("CHOOSE A PERFORMER", TextAt("SlotSelectPanel/Window/Title"));
        Assert.IsNull(_menu.GetComponent<ConfirmDialogCanvasView>(), "the old yes/no dialog is gone");
        Assert.AreEqual(_menu.transform.childCount - 1, _menu.transform.Find(Naming).GetSiblingIndex(),
            "the naming card draws over the slot screen");

        // Card wording: empty slots invite, a filled one names its performer and play time.
        Assert.AreEqual("EMPTY", TextAt(Slot1 + "/PlayBtn/Label"));
        StringAssert.EndsWith("press to take this place", TextAt(Slot1 + "/PlayBtn/Details"));
        Assert.AreEqual("Pantalone", TextAt(Slot3 + "/PlayBtn/Label"));
        StringAssert.StartsWith("Act I · Scene 1\n1 h 05 m played", TextAt(Slot3 + "/PlayBtn/Details"));
        StringAssert.DoesNotContain("Tickets", TextAt(Slot3 + "/PlayBtn/Details"));

        // Under the cursor: the card lifts (scale), its outline turns gold and only its strip changes.
        yield return null;
        var card1 = GameObjectAt(Slot1).GetComponent<SlotCard>();
        var card3 = GameObjectAt(Slot3).GetComponent<SlotCard>();
        var outline3 = GameObjectAt(Slot3 + "/PlayBtn").GetComponent<Outline>();
        Assert.AreEqual("TAKE THE STAGE", TextAt(Slot3 + "/PlayBtn/StripBand/StripLabel"), "slot 3 is preselected (active)");
        Assert.AreEqual("SELECT", TextAt(Slot1 + "/PlayBtn/StripBand/StripLabel"));
        Assert.Greater(card3.transform.localScale.x, 1f, "the focused card lifts");
        Assert.AreEqual(1f, card1.transform.localScale.x, 0.001f, "only one card is lifted");
        Assert.AreEqual(SlotCard.GoldBorder, outline3.effectColor, "the focused card gets the gold border");

        // Focusing the erase control says what it does instead of what taking the card does.
        EventSystem.current.SetSelectedGameObject(GameObjectAt(Slot3 + "/DeleteBtn"));
        yield return null;
        Assert.AreEqual("HOLD TO ERASE", TextAt(Slot3 + "/PlayBtn/StripBand/StripLabel"));

        // Hold erase on the filled card: progress shows and the card text blurs under it, then the slot is gone.
        Assert.IsNull(_menu.transform.Find(Slot3 + "/EraseConfirm"), "no confirmation text covers the act");
        var progress3 = GameObjectAt(Slot3 + "/PlayBtn/EraseProgress").GetComponent<Image>();
        var hold3 = GameObjectAt(Slot3 + "/DeleteBtn").GetComponent<HoldToEraseButton>();
        hold3.OnPointerDown(new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left });
        yield return new WaitForSecondsRealtime(0.5f);
        Assert.Greater(progress3.fillAmount, 0f, "holding shows progress");
        Assert.AreEqual("RELEASE TO KEEP", TextAt(Slot3 + "/PlayBtn/StripBand/StripLabel"));
        var title3 = GameObjectAt(Slot3 + "/PlayBtn/Label").GetComponent<TMP_Text>();
        var details3 = GameObjectAt(Slot3 + "/PlayBtn/Details").GetComponent<TMP_Text>();
        Assert.Less(title3.fontMaterial.GetFloat("_Sharpness"), -0.25f, "holding softly blurs the performer name");
        Assert.Less(details3.fontMaterial.GetFloat("_Sharpness"), -0.25f, "holding softly blurs the act");
        yield return new WaitForSecondsRealtime(0.8f);
        Assert.IsFalse(_save.Peek(2).Exists, "the hold erased the slot");
        Assert.AreEqual("EMPTY", TextAt(Slot3 + "/PlayBtn/Label"));
        Assert.AreEqual(0f, title3.fontMaterial.GetFloat("_Sharpness"), "the blur leaves with the erase");
        Assert.AreEqual(0f, details3.fontMaterial.GetFloat("_Sharpness"));
        hold3.OnPointerUp(new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left });

        // Taking an empty slot opens the naming card with a suggested name, selected so typing replaces it.
        Click(Slot1 + "/PlayBtn");
        yield return null;
        Assert.IsTrue(GameObjectAt(Naming).activeSelf);
        var input = GameObjectAt(Naming + "/NamingWindow/NameInput").GetComponent<TMP_InputField>();
        Assert.AreEqual(PerformerNames.MaxLength, input.characterLimit);
        string suggested = input.text;
        CollectionAssert.Contains((ICollection)PerformerNames.All, suggested);
        Assert.AreEqual(0, input.selectionAnchorPosition, "the suggestion is selected");
        Assert.AreEqual(suggested.Length, input.selectionFocusPosition);

        // Cancel closes it and leaves the slot empty; choosing again reopens it.
        Click(Naming + "/NamingWindow/CancelBtn");
        yield return null;
        Assert.IsFalse(GameObjectAt(Naming).activeSelf);
        Assert.IsFalse(_save.Peek(0).Exists);

        Click(Slot1 + "/PlayBtn");
        yield return null;
        string first = input.text;
        Click(Naming + "/NamingWindow/AnotherNameBtn");
        yield return null;
        string rerolled = input.text;
        Assert.AreNotEqual(first, rerolled, "\"another name\" always changes the suggestion");

        // A blank name falls back to the suggestion, and taking the card enters the hub.
        input.text = "   ";
        Click(Naming + "/NamingWindow/SubmitBtn");
        yield return null;
        Assert.AreEqual(rerolled, _save.Data.performerName);
        Assert.AreEqual(rerolled, _save.Peek(0).PerformerName);
        Assert.AreEqual(1, _flow.HubEntered);
        Assert.IsFalse(GameObjectAt(Naming).activeSelf);
    }

    private void Click(string path)
    {
        GameObjectAt(path).GetComponent<Button>().onClick.Invoke();
    }

    private string TextAt(string path) => GameObjectAt(path).GetComponent<TMP_Text>().text;

    private GameObject GameObjectAt(string path)
    {
        Transform found = _menu.transform.Find(path);
        Assert.IsNotNull(found, path);
        return found.gameObject;
    }

    private class FakeFlow : IGameFlow
    {
        public int HubEntered { get; private set; }
        public int MainMenuEntered { get; private set; }
        public int Quits { get; private set; }

        public void EnterHub() => HubEntered++;
        public void EnterMainMenu() => MainMenuEntered++;
        public void Quit() => Quits++;
    }
}
