using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

/// <summary>Which device the menus think the player is holding.</summary>
public class InputAndMenuPlayModeTests
{
    private InputSettings.BackgroundBehavior _background;
    private InputSettings.EditorInputBehaviorInPlayMode _editorBehavior;
    private Gamepad _pad;
    private Keyboard _keyboard;

    [SetUp]
    public void SetUp()
    {
        _background = InputSystem.settings.backgroundBehavior;
        _editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        _pad = InputSystem.AddDevice<Gamepad>();
        _keyboard = InputSystem.AddDevice<Keyboard>();
    }

    [TearDown]
    public void TearDown()
    {
        // A test that fails while paused must not leave time stopped for the ones after it.
        if (UIManager.Instance != null) UIManager.Instance.Resume();
        Time.timeScale = 1f;
        InputSystem.RemoveDevice(_pad);
        InputSystem.RemoveDevice(_keyboard);
        InputSystem.settings.backgroundBehavior = _background;
        InputSystem.settings.editorInputBehaviorInPlayMode = _editorBehavior;
    }

    [UnityTest]
    public IEnumerator AKeyPress_KeepsTheKeyboard_WhileAWornControllerStaysOffCentre()
    {
        InputDeviceTracker tracker = InputDeviceTracker.EnsureInstance();
        // A worn stick and trigger that never come back to rest.
        var worn = new GamepadState { leftStick = new Vector2(0.35f, 0f), rightTrigger = 0.55f };
        yield return Send(_pad, worn);

        InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.A));
        yield return null;
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
        yield return null;

        for (int i = 0; i < 10; i++) yield return Send(_pad, worn);

        Assert.AreEqual(InputDeviceKind.KeyboardMouse, tracker.CurrentDevice);
    }

    [UnityTest]
    public IEnumerator PressingAButton_OrPushingAStickFromRest_SwitchesToTheGamepad()
    {
        InputDeviceTracker tracker = InputDeviceTracker.EnsureInstance();
        yield return Send(_pad, new GamepadState());
        tracker.SetActiveDevice(InputDeviceKind.KeyboardMouse);

        yield return Send(_pad, new GamepadState(GamepadButton.South));
        Assert.AreEqual(InputDeviceKind.Gamepad, tracker.CurrentDevice, "button press");

        yield return Send(_pad, new GamepadState());
        tracker.SetActiveDevice(InputDeviceKind.KeyboardMouse);
        yield return Send(_pad, new GamepadState { leftStick = new Vector2(0f, 1f) });
        Assert.AreEqual(InputDeviceKind.Gamepad, tracker.CurrentDevice, "stick pushed from rest");
    }

    [UnityTest]
    public IEnumerator ADriftingStick_ReadsAsCentred()
    {
        InputDeviceTracker.EnsureInstance();
        yield return Send(_pad, new GamepadState { leftStick = new Vector2(0f, 0.3f) });

        Assert.AreEqual(Vector2.zero, _pad.leftStick.ReadValue(), "menus and movement must not see this drift");

        yield return Send(_pad, new GamepadState { leftStick = new Vector2(0f, 1f) });
        Assert.Greater(_pad.leftStick.ReadValue().y, 0.9f, "a full push still reads as full");
    }

    [UnityTest]
    public IEnumerator TheMenuPlaceholderMusic_StopsWhenARunStarts_AndPauseMufflesHard()
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
        yield return new WaitForSecondsRealtime(1.5f);
        SoundManager sound = SoundManager.Instance;
        Assert.IsTrue(sound.IsMusicPlaying(), "the title screen plays the placeholder");

        UIManager.Instance.StartGame();
        yield return new WaitForSecondsRealtime(1.5f);
        Assert.AreEqual(SoundId.MusicAct1, sound.SceneMusic);
        Assert.IsFalse(sound.IsMusicPlaying(), "no Act I clip yet, so the run is silent");

        UIManager.Instance.Pause();
        yield return new WaitForSecondsRealtime(1f);
        Assert.Less(sound.CurrentLowpassHz, 1500f, "pause muffles clearly");
        UIManager.Instance.Resume();
    }

    private static IEnumerator Send(Gamepad pad, GamepadState state)
    {
        InputSystem.QueueStateEvent(pad, state);
        yield return null;
        yield return null;
    }
}
