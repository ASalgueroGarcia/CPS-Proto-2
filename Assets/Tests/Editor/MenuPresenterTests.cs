using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// The menu logic driven through fake views - the same seam a diegetic (in-world) view will
/// plug into. The fakes can hold their show / hide "animations" open, like an in-world menu
/// would, to prove the presenters wait for them and ignore input meanwhile.
/// </summary>
public class MenuPresenterTests
{
    private TempSaveFolder _folder;
    private SaveService _save;
    private SettingsService _settings;
    private FakeMainMenuView _menuView;
    private FakeSlotView _slotView;
    private FakeSettingsView _settingsView;
    private FakeFlow _flow;
    private SlotSelectPresenter _slots;
    private SettingsPresenter _settingsPresenter;
    private MainMenuPresenter _main;

    [SetUp]
    public void SetUp()
    {
        _folder = new TempSaveFolder();
        _save = new SaveService(_folder.Store);
        _settings = new SettingsService(_folder.Store);
        _settings.Load();

        _menuView = new FakeMainMenuView();
        _slotView = new FakeSlotView();
        _settingsView = new FakeSettingsView();
        _flow = new FakeFlow();

        _slots = new SlotSelectPresenter(_slotView, _save, _flow, () => "Harlequin");
        _settingsPresenter = new SettingsPresenter(_settingsView, _settings);
        _main = new MainMenuPresenter(_menuView, _slots, _settingsPresenter, _flow, anySaveExists: () => _save.HasAnySave());
        _main.Open();
    }

    [TearDown]
    public void TearDown()
    {
        _main.Dispose();
        _slots.Dispose();
        _settingsPresenter.Dispose();
        _folder.Dispose();
    }

    [Test]
    public void MainMenu_PlayLabel_IsNewGameWithoutSaves_AndResumeWithOne()
    {
        Assert.AreEqual(MainMenuPresenter.NewGameLabel, _menuView.PlayLabel, "Fresh install: no save yet.");

        _save.SelectSlot(0, "Pantalone");
        _save.Save();
        _main.Open();
        Assert.AreEqual(MainMenuPresenter.ResumeLabel, _menuView.PlayLabel, "A slot holds a save now.");

        _menuView.ResumeRequested?.Invoke();
        _slotView.EraseRequested?.Invoke(0);
        _slotView.BackRequested?.Invoke();
        Assert.AreEqual(MainMenuPresenter.NewGameLabel, _menuView.PlayLabel, "Deleting the last save switches the label back.");
    }

    [Test]
    public void Resume_OpensTheSlots_AndBackReturnsToTheMenu()
    {
        _menuView.ResumeRequested?.Invoke();

        Assert.IsFalse(_menuView.Visible);
        Assert.IsTrue(_slotView.Visible);
        Assert.AreEqual(SaveService.SlotCount, _slotView.Slots.Count);
        Assert.IsFalse(_slotView.Slots[0].Exists);

        _slotView.BackRequested?.Invoke();

        Assert.IsFalse(_slotView.Visible);
        Assert.IsTrue(_menuView.Visible);
    }

    [Test]
    public void ALockedSlot_IsReadAgain_InsteadOfPlayedFromNothing()
    {
        new SaveService(_folder.Store).SelectSlot(0);
        _menuView.ResumeRequested?.Invoke();

        using (new FileStream(_folder.FilePath(SaveService.FileNameOf(0)), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            _slotView.SlotChosen?.Invoke(0);

            Assert.IsFalse(_save.HasActiveSlot);
            Assert.AreEqual(0, _flow.HubEntered);
            Assert.IsTrue(_slotView.Visible);
            Assert.IsTrue(_slotView.Slots[0].Locked);
        }

        _slotView.SlotChosen?.Invoke(0);

        Assert.AreEqual(0, _save.ActiveSlot, "Plays once the other program lets go.");
        Assert.AreEqual(1, _flow.HubEntered);
    }

    [Test]
    public void ChoosingAnExistingSlot_TakesTheStage_AndStartsTheGameFromIt()
    {
        _save.SelectSlot(2);
        _save.Save();
        _menuView.ResumeRequested?.Invoke();

        _slotView.SlotChosen?.Invoke(2);

        Assert.AreEqual(2, _save.ActiveSlot);
        Assert.IsFalse(_slotView.NamingOpen, "A filled slot needs no name.");
        Assert.IsFalse(_save.Data.firstLaunchDone, "Set by the first run, so a lobby intro can still see it.");
        Assert.AreEqual(1, _flow.HubEntered);
        Assert.IsFalse(_slotView.Visible);
    }

    [Test]
    public void ChoosingAnEmptySlot_OpensTheNamingCard_AndTakingTheStageNamesIt()
    {
        _menuView.ResumeRequested?.Invoke();

        _slotView.SlotChosen?.Invoke(2);

        Assert.IsFalse(_save.HasActiveSlot, "Nothing is chosen until the name is accepted.");
        Assert.IsTrue(_slotView.Visible);
        Assert.IsTrue(_slotView.NamingOpen);
        Assert.AreEqual(2, _slotView.NamingSlot);
        Assert.AreEqual("Harlequin", _slotView.SuggestedName);
        Assert.AreEqual(0, _flow.HubEntered);

        _slotView.PerformerNameSubmitted?.Invoke("Pulcinella");

        Assert.AreEqual(2, _save.ActiveSlot);
        Assert.AreEqual("Pulcinella", _save.Data.performerName);
        Assert.AreEqual("Pulcinella", new SaveService(_folder.Store).Peek(2).PerformerName);
        Assert.IsFalse(_slotView.NamingOpen);
        Assert.AreEqual(1, _flow.HubEntered);
        Assert.IsFalse(_slotView.Visible);
    }

    [Test]
    public void BlankPerformerName_FallsBackToTheSuggestedDefault()
    {
        _menuView.ResumeRequested?.Invoke();
        _slotView.SlotChosen?.Invoke(0);

        _slotView.PerformerNameSubmitted?.Invoke("   ");

        Assert.AreEqual(0, _save.ActiveSlot);
        Assert.AreEqual("Harlequin", _save.Data.performerName);
        Assert.AreEqual(1, _flow.HubEntered);
    }

    [Test]
    public void ChoosingAnEmptySlot_TreatsANameOverFourteenCharactersAsCut()
    {
        _menuView.ResumeRequested?.Invoke();
        _slotView.SlotChosen?.Invoke(1);

        _slotView.PerformerNameSubmitted?.Invoke("ABCDEFGHIJKLMNOPQRST");

        Assert.AreEqual("ABCDEFGHIJKLMN", _save.Data.performerName);
    }

    [Test]
    public void TheActiveSlot_IsPreselected()
    {
        _save.SelectSlot(1);

        _menuView.ResumeRequested?.Invoke();

        Assert.AreEqual(1, _slotView.Preselected);
    }

    [Test]
    public void Erase_DeletesTheSlot_AndRedrawsWithoutReplayingTheShow()
    {
        _save.SelectSlot(0);
        _save.Save();
        _menuView.ResumeRequested?.Invoke();

        _slotView.EraseRequested?.Invoke(0);

        Assert.IsFalse(_save.Peek(0).Exists);
        Assert.IsFalse(_slotView.Slots[0].Exists, "The cards are redrawn after erasing.");
        Assert.AreEqual(1, _slotView.ShowCount, "Redrawing doesn't replay the show animation.");
        Assert.AreEqual(0, _flow.HubEntered);
    }

    [Test]
    public void ErasingAnEmptySlot_DoesNothing()
    {
        _menuView.ResumeRequested?.Invoke();

        _slotView.EraseRequested?.Invoke(1);

        Assert.IsFalse(_save.Peek(1).Exists);
        Assert.AreEqual(1, _slotView.ShowCount);
    }

    [Test]
    public void WhileTheNamingCardIsOpen_TheSlotsTakeNoInput()
    {
        _menuView.ResumeRequested?.Invoke();
        _slotView.SlotChosen?.Invoke(0);
        Assert.IsTrue(_slotView.NamingOpen);

        _slotView.SlotChosen?.Invoke(1);
        _slotView.EraseRequested?.Invoke(2);
        _slotView.BackRequested?.Invoke();

        Assert.AreEqual(-1, _save.ActiveSlot, "no game started behind the naming card");
        Assert.AreEqual(0, _flow.HubEntered);
        Assert.AreEqual(1, _slotView.OpenNamingCalls, "no second naming card replacing the first");
        Assert.IsTrue(_slotView.Visible, "still on the slot screen");
        Assert.IsTrue(_slotView.NamingOpen);

        _slotView.PerformerNameSubmitted?.Invoke("Pierrot");
        Assert.AreEqual(0, _save.ActiveSlot);
        Assert.AreEqual("Pierrot", _save.Data.performerName);
        Assert.AreEqual(1, _flow.HubEntered, "input comes back once the name is accepted");
    }

    [Test]
    public void CancellingTheNamingCard_KeepsTheSlotEmpty_AndAllowsChoosingAgain()
    {
        _menuView.ResumeRequested?.Invoke();
        _slotView.SlotChosen?.Invoke(0);
        Assert.IsTrue(_slotView.NamingOpen);

        _slotView.PerformerNameCancelled?.Invoke();

        Assert.IsFalse(_slotView.NamingOpen);
        Assert.IsTrue(_slotView.Visible);
        Assert.IsFalse(_save.Peek(0).Exists);
        Assert.AreEqual(0, _flow.HubEntered);

        _slotView.SlotChosen?.Invoke(1);
        Assert.IsTrue(_slotView.NamingOpen);
        Assert.AreEqual(1, _slotView.NamingSlot);
    }

    [Test]
    public void TransitionsWaitForTheViews_AndIgnoreInputMeanwhile()
    {
        new SaveService(_folder.Store).SelectSlot(0);
        _menuView.Deferred = true;
        _slotView.Deferred = true;

        _menuView.ResumeRequested?.Invoke();
        _menuView.ResumeRequested?.Invoke();
        _menuView.SettingsRequested?.Invoke();
        Assert.IsFalse(_slotView.Visible, "the slots wait for the title to finish hiding");

        _menuView.Complete();
        Assert.AreEqual(1, _slotView.ShowCount, "the slots start showing once the title is gone");
        Assert.AreEqual(0, _settingsView.ShowCount, "the second press was ignored");

        _slotView.SlotChosen?.Invoke(1);
        Assert.AreEqual(0, _slotView.OpenNamingCalls, "no input until the slots finished showing");

        _slotView.Complete();
        Assert.IsTrue(_slotView.Visible);
        _slotView.SlotChosen?.Invoke(0);
        _slotView.SlotChosen?.Invoke(0);
        _slotView.Complete();

        Assert.AreEqual(1, _flow.HubEntered, "a double press starts one game, after the slots hid");
    }

    [Test]
    public void Settings_ShowTheCurrentValues_ApplyChanges_AndSaveOnBack()
    {
        _settings.SetMusicVolume(0.3f);
        _settings.SetResolution(1280, 720);

        _menuView.SettingsRequested?.Invoke();

        Assert.IsFalse(_menuView.Visible);
        Assert.IsTrue(_settingsView.Visible);
        Assert.AreEqual(0.3f, _settingsView.State.MusicVolume);
        Assert.AreEqual(4, _settingsView.State.ResolutionIndex, "1280 x 720, after Native and three others.");
        Assert.AreEqual(DisplaySettings.Resolutions.Length + 1, _settingsView.State.ResolutionOptions.Count);
        Assert.AreEqual(1, _settingsView.State.DisplayModeIndex, "Borderless by default.");

        _settingsView.MasterVolumeChanged?.Invoke(0.4f);
        _settingsView.ResolutionChanged?.Invoke(2);
        _settingsView.DisplayModeChanged?.Invoke(2);
        Assert.AreEqual(0.4f, _settings.Data.masterVolume, "Applied live, before Back.");

        _settingsView.BackRequested?.Invoke();

        Assert.IsTrue(_menuView.Visible);
        Assert.IsFalse(_settingsView.Visible);
        var reloaded = new SettingsService(_folder.Store);
        reloaded.Load();
        Assert.AreEqual(0.4f, reloaded.Data.masterVolume);
        Assert.AreEqual(1920, reloaded.Data.resolutionWidth);
        Assert.AreEqual(FullScreenMode.Windowed, reloaded.Data.FullscreenMode);
    }

    [Test]
    public void Native_IsTheFirstEntry_SoTheMenuNeverShowsAGuess()
    {
        _menuView.SettingsRequested?.Invoke();
        Assert.AreEqual(0, _settings.Data.resolutionWidth, "native until the player picks one");
        Assert.AreEqual(0, _settingsView.State.ResolutionIndex);
        StringAssert.StartsWith("Native (", _settingsView.State.ResolutionOptions[0]);

        _settingsView.ResolutionChanged?.Invoke(1);
        Assert.AreEqual(2560, _settings.Data.resolutionWidth, "every listed size is a real change");

        _settingsView.ResolutionChanged?.Invoke(0);
        Assert.AreEqual(0, _settings.Data.resolutionWidth, "and Native goes back");
    }

    [Test]
    public void Windowed_WithoutAResolution_TakesAListedSize_AndTheMenuShowsIt()
    {
        _menuView.SettingsRequested?.Invoke();

        _settingsView.DisplayModeChanged?.Invoke(2);

        Assert.AreEqual(FullScreenMode.Windowed, _settings.Data.FullscreenMode);
        Assert.AreNotEqual(0, _settings.Data.resolutionWidth, "switching to windowed never opens a desktop-sized window by itself");
        Vector2Int shown = DisplaySettings.Resolutions[_settingsView.State.ResolutionIndex - 1];
        Assert.AreEqual(shown.x, _settings.Data.resolutionWidth);
        Assert.AreEqual(shown.y, _settings.Data.resolutionHeight);

        _settingsView.ResolutionChanged?.Invoke(0);
        Assert.AreEqual(0, _settings.Data.resolutionWidth, "picking Native while windowed is the player's choice: a screen-sized window");
    }

    [Test]
    public void Exit_QuitsTheGame()
    {
        _menuView.ExitRequested?.Invoke();

        Assert.AreEqual(1, _flow.Quits);
    }

    [Test]
    public void SettingsFromMainMenu_TogglesMenuDistortion_OnOpenCloseAndDispose()
    {
        _main.Dispose();

        var distortionLog = new List<bool>();
        var customMain = new MainMenuPresenter(_menuView, _slots, _settingsPresenter, _flow, distortionLog.Add);
        try
        {
            customMain.Open();
            _menuView.SettingsRequested?.Invoke();

            CollectionAssert.AreEqual(new[] { true }, distortionLog, "Opening settings from the main menu enables menu distortion.");

            _settingsView.BackRequested?.Invoke();

            CollectionAssert.AreEqual(new[] { true, false }, distortionLog, "Leaving settings restores normal music.");

            // Disposing while settings is still open must also clear distortion cleanly.
            _menuView.SettingsRequested?.Invoke();
            CollectionAssert.AreEqual(new[] { true, false, true }, distortionLog);
        }
        finally
        {
            customMain.Dispose();
        }

        CollectionAssert.AreEqual(new[] { true, false, true, false }, distortionLog);
    }

    [Test]
    public void AfterDispose_TheViewsNoLongerDriveAnything()
    {
        _main.Dispose();
        _slots.Dispose();

        _menuView.ResumeRequested?.Invoke();
        _slotView.SlotChosen?.Invoke(0);

        Assert.IsFalse(_slotView.Visible);
        Assert.IsFalse(_save.HasActiveSlot);
        Assert.AreEqual(0, _flow.HubEntered);
    }

    // Show / Hide finish at once, or - with Deferred - only when the test calls Complete(),
    // like an in-world view whose animation is still playing.
    private abstract class FakeView : IMenuView
    {
        private readonly Queue<Action> _pending = new Queue<Action>();

        public bool Deferred { get; set; }
        public bool Visible { get; private set; }
        public int ShowCount { get; private set; }

        public void Show(Action onShown = null)
        {
            ShowCount++;
            Run(() => Visible = true, onShown);
        }

        public void Hide(Action onHidden = null) => Run(() => Visible = false, onHidden);

        public void Complete()
        {
            while (_pending.Count > 0) _pending.Dequeue()();
        }

        private void Run(Action change, Action done)
        {
            if (Deferred)
            {
                _pending.Enqueue(() => { change(); done?.Invoke(); });
                return;
            }

            change();
            done?.Invoke();
        }
    }

    private class FakeMainMenuView : FakeView, IMainMenuView
    {
        public Action ResumeRequested;
        public Action SettingsRequested;
        public Action ExitRequested;
        public string PlayLabel { get; private set; }

        event Action IMainMenuView.ResumeRequested { add => ResumeRequested += value; remove => ResumeRequested -= value; }
        event Action IMainMenuView.SettingsRequested { add => SettingsRequested += value; remove => SettingsRequested -= value; }
        event Action IMainMenuView.ExitRequested { add => ExitRequested += value; remove => ExitRequested -= value; }

        public void SetPlayLabel(string label) => PlayLabel = label;
    }

    private class FakeSlotView : FakeView, ISlotSelectView
    {
        public Action<int> SlotChosen;
        public Action<int> EraseRequested;
        public Action<string> PerformerNameSubmitted;
        public Action PerformerNameCancelled;
        public Action BackRequested;

        public IReadOnlyList<SlotSummary> Slots { get; private set; }
        public int Preselected { get; private set; } = -1;
        public bool NamingOpen { get; private set; }
        public int NamingSlot { get; private set; } = -1;
        public string SuggestedName { get; private set; }
        public int OpenNamingCalls { get; private set; }

        event Action<int> ISlotSelectView.SlotChosen { add => SlotChosen += value; remove => SlotChosen -= value; }
        event Action<int> ISlotSelectView.EraseRequested { add => EraseRequested += value; remove => EraseRequested -= value; }
        event Action<string> ISlotSelectView.PerformerNameSubmitted { add => PerformerNameSubmitted += value; remove => PerformerNameSubmitted -= value; }
        event Action ISlotSelectView.PerformerNameCancelled { add => PerformerNameCancelled += value; remove => PerformerNameCancelled -= value; }
        event Action ISlotSelectView.BackRequested { add => BackRequested += value; remove => BackRequested -= value; }

        public void SetSlots(IReadOnlyList<SlotSummary> slots, int preselectedSlot)
        {
            Slots = slots;
            Preselected = preselectedSlot;
        }

        public void OpenNaming(int slot, string suggestedName)
        {
            OpenNamingCalls++;
            NamingOpen = true;
            NamingSlot = slot;
            SuggestedName = suggestedName;
        }

        public void CloseNaming() => NamingOpen = false;
    }

    private class FakeSettingsView : FakeView, ISettingsView
    {
        public Action<float> MasterVolumeChanged;
        public Action<float> MusicVolumeChanged;
        public Action<float> SfxVolumeChanged;
        public Action<int> ResolutionChanged;
        public Action<int> DisplayModeChanged;
        public Action BackRequested;

        public SettingsViewState State { get; private set; }

        event Action<float> ISettingsView.MasterVolumeChanged { add => MasterVolumeChanged += value; remove => MasterVolumeChanged -= value; }
        event Action<float> ISettingsView.MusicVolumeChanged { add => MusicVolumeChanged += value; remove => MusicVolumeChanged -= value; }
        event Action<float> ISettingsView.SfxVolumeChanged { add => SfxVolumeChanged += value; remove => SfxVolumeChanged -= value; }
        event Action<int> ISettingsView.ResolutionChanged { add => ResolutionChanged += value; remove => ResolutionChanged -= value; }
        event Action<int> ISettingsView.DisplayModeChanged { add => DisplayModeChanged += value; remove => DisplayModeChanged -= value; }
        event Action ISettingsView.BackRequested { add => BackRequested += value; remove => BackRequested -= value; }

        public void SetState(SettingsViewState state) => State = state;
    }

    private class FakeFlow : IGameFlow
    {
        public int HubEntered { get; private set; }
        public int MainMenus { get; private set; }
        public int Quits { get; private set; }

        public void EnterHub() => HubEntered++;
        public void EnterMainMenu() => MainMenus++;
        public void Quit() => Quits++;
    }
}
