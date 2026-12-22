using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

/// <summary>
/// Which way a dash goes and which way the player looks while dashing: both follow the last
/// move input, and the turn is instant. Driven with a real keyboard device, so the whole path
/// from the key press to the dash is covered.
/// </summary>
public class DashFacingPlayModeTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const string InputAssetPath = "Assets/_Game/Settings/InputSystem_Actions.inputactions";

    /// <summary>Longer than the dash itself (PlayerConfig.dashDuration, 0.2s by default).</summary>
    private const float DashOverSeconds = 0.4f;

    private readonly List<Object> _created = new List<Object>();
    private InputSettings.BackgroundBehavior _background;
    private InputSettings.EditorInputBehaviorInPlayMode _editorBehavior;
    private Keyboard _keyboard;
    private Player _player;

    [SetUp]
    public void SetUp()
    {
        _background = InputSystem.settings.backgroundBehavior;
        _editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        _keyboard = InputSystem.AddDevice<Keyboard>();
        _player = NewPlayer();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (Object created in _created)
        {
            if (created != null) Object.Destroy(created);
        }
        _created.Clear();
        InputSystem.RemoveDevice(_keyboard);
        InputSystem.settings.backgroundBehavior = _background;
        InputSystem.settings.editorInputBehaviorInPlayMode = _editorBehavior;
    }

    [UnityTest]
    public IEnumerator DashingBackwards_SnapsThePlayerToFaceTheDash()
    {
        yield return null;
        _player.transform.forward = Vector3.forward;

        yield return Press(Key.S, Key.Space);

        Assert.AreEqual(Player.PlayerState.Dashing, _player.currentState, "the dash must have started");
        AssertPointsAt(Vector3.back, _player.Dash.CurrentDirection, "the dash goes where the input points");
        AssertPointsAt(Vector3.back, _player.transform.forward, "the player faces the dash from its first frame");
    }

    [UnityTest]
    public IEnumerator DashingWithNoKeyHeld_GoesTowardsTheLastInput_NotTheFacing()
    {
        yield return Press(Key.D);
        yield return Press();
        // An attack can leave the player facing somewhere else than where they last moved.
        _player.transform.forward = Vector3.back;

        yield return Press(Key.Space);

        AssertPointsAt(Vector3.right, _player.Dash.CurrentDirection, "the dash follows the last input");
        AssertPointsAt(Vector3.right, _player.transform.forward, "the player faces the dash");
    }

    [UnityTest]
    public IEnumerator AnInputTappedDuringADash_IsTheLastInputForTheNextOne()
    {
        yield return Press(Key.D, Key.Space);
        yield return Press(Key.W);
        Assert.AreEqual(Player.PlayerState.Dashing, _player.currentState, "W has to be tapped while the dash still runs");
        yield return Press();
        yield return new WaitForSeconds(DashOverSeconds);

        yield return Press(Key.Space);

        AssertPointsAt(Vector3.forward, _player.Dash.CurrentDirection, "the tap during the first dash is the last input");
    }

    [UnityTest]
    public IEnumerator DashingBeforeAnyInput_GoesTheWayThePlayerFaces()
    {
        yield return null;
        _player.transform.forward = Vector3.left;

        yield return Press(Key.Space);

        Assert.AreEqual(Player.PlayerState.Dashing, _player.currentState, "the dash must have started");
        AssertPointsAt(Vector3.left, _player.Dash.CurrentDirection, "with no input yet, the facing is all there is");
    }

    // ---- helpers ------------------------------------------------------------------------------

    /// <summary>Holds exactly these keys (none = all released) for one frame of game logic.</summary>
    private IEnumerator Press(params Key[] keys)
    {
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));
        yield return null;
    }

    private static void AssertPointsAt(Vector3 expected, Vector3 actual, string message) =>
        Assert.Less(Vector3.Angle(expected, actual), 1f, $"{message} (expected {expected}, got {actual})");

    /// <summary>
    /// A player with only what a dash needs: a character controller, a config with no gravity
    /// and the real move and dash bindings. Built inactive so Awake() sees all of it.
    /// </summary>
    private Player NewPlayer()
    {
        var go = new GameObject("TestPlayer");
        go.SetActive(false);
        _created.Add(go);

        Health health = go.AddComponent<Health>();
        SetField(health, "checkFall", false);

        PlayerConfig config = ScriptableObject.CreateInstance<PlayerConfig>();
        config.gravity = 0f;
        _created.Add(config);

        // A copy, so enabling and disabling the actions never touches the project's asset.
        InputActionAsset actions = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputAssetPath));
        _created.Add(actions);

        Player player = go.AddComponent<Player>();
        SetField(player, "config", config);
        player.controller = go.AddComponent<CharacterController>();
        player.moveAction = NewReference(actions, "Player/Move");
        player.dashAction = NewReference(actions, "Player/Dash");

        go.SetActive(true);
        return player;
    }

    private InputActionReference NewReference(InputActionAsset actions, string path)
    {
        InputActionReference reference = InputActionReference.Create(actions.FindAction(path, throwIfNotFound: true));
        _created.Add(reference);
        return reference;
    }

    private static void SetField(object target, string field, object value)
    {
        FieldInfo info = target.GetType().GetField(field, Any);
        Assert.IsNotNull(info, $"{target.GetType().Name} has no field '{field}' - this test needs updating.");
        info.SetValue(target, value);
    }
}
