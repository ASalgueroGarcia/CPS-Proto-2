using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

/// <summary>
/// The player eases into the direction the keys ask for. A tap is shorter than that turn, so the
/// turn has to finish by itself once the key is up. Driven with a real keyboard device.
/// </summary>
public class PlayerTurnPlayModeTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const string InputAssetPath = "Assets/_Game/Settings/InputSystem_Actions.inputactions";
    private const float FrameSeconds = 1f / 60f;
    private const int TapFrames = 3;

    /// <summary>Well past the end of any turn.</summary>
    private const int TurnOverFrames = 90;

    private readonly List<Object> _created = new List<Object>();
    private InputSettings.BackgroundBehavior _background;
    private InputSettings.EditorInputBehaviorInPlayMode _editorBehavior;
    private Keyboard _keyboard;
    private Player _player;
    private Transform _model;

    [SetUp]
    public void SetUp()
    {
        _background = InputSystem.settings.backgroundBehavior;
        _editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        // Fixed frame time: how far a tap turns the player depends on it.
        Time.captureDeltaTime = FrameSeconds;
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
        Time.captureDeltaTime = 0f;
        InputSystem.settings.backgroundBehavior = _background;
        InputSystem.settings.editorInputBehaviorInPlayMode = _editorBehavior;
    }

    [UnityTest]
    public IEnumerator ATap_FinishesTheTurn_WithoutSnapping()
    {
        yield return Hold(1);

        yield return Hold(TapFrames, Key.D);
        yield return Hold(1);
        Assert.Greater(Vector3.Angle(Vector3.right, _player.transform.forward), 10f, "the turn is still gradual");

        yield return Hold(TurnOverFrames);
        AssertFaces(Vector3.right, "the tap must end up facing the key that was pressed");
    }

    [UnityTest]
    public IEnumerator ATapBackwards_TurnsAllTheWay_AndStaysUpright()
    {
        yield return Hold(1);

        yield return Hold(TapFrames, Key.S);
        Assert.Greater(_player.transform.up.y, 0.999f, "a half turn goes around, not over the top");

        yield return Hold(TurnOverFrames);
        AssertFaces(Vector3.back, "a half turn has to finish too");
    }

    [UnityTest]
    public IEnumerator ReleasingADiagonal_OneKeyJustBeforeTheOther_KeepsTheDiagonal()
    {
        yield return Hold(TurnOverFrames, Key.W, Key.D);
        yield return Hold(2, Key.D);

        yield return Hold(TurnOverFrames);

        AssertFaces(new Vector3(1f, 0f, 1f), "two fingers never lift on the same frame: that is not a turn to the right");
    }

    [UnityTest]
    public IEnumerator DroppingOneKeyOfADiagonal_AndHoldingTheOther_TurnsToIt()
    {
        yield return Hold(TurnOverFrames, Key.W, Key.D);
        yield return Hold(12, Key.D);

        yield return Hold(TurnOverFrames);

        AssertFaces(Vector3.right, "the key that stayed down is a real change of direction");
    }

    [UnityTest]
    public IEnumerator ADash_DropsTheTurnThatWasLeft()
    {
        yield return Hold(1);
        yield return Hold(TapFrames, Key.D);
        yield return Hold(1, Key.Space);
        Assert.AreEqual(Player.PlayerState.Dashing, _player.currentState, "the dash must have started");
        Vector3 dashFacing = _player.transform.forward;

        yield return Hold(TurnOverFrames);

        Assert.AreEqual(Player.PlayerState.Idle, _player.currentState, "the dash must be over");
        AssertFaces(dashFacing, "the player must not swing round to an old tap after the dash");
    }

    [UnityTest]
    public IEnumerator TurningWhileRunning_LeansTheModelIntoTheTurn_AndStraightensUp()
    {
        yield return Hold(TurnOverFrames, Key.W);
        Assert.AreEqual(0f, LeanToTheRight(), 0.1f, "running straight must not lean");

        float right = 0f;
        yield return Hold(20, () => right = Mathf.Max(right, LeanToTheRight()), Key.D);
        Debug.Log($"[lean] peak on a 90 degree turn: {right:F1}");
        Assert.Greater(right, 5f, "turning right leans to the right");
        Assert.LessOrEqual(right, _player.Config.maxTurnLean + 0.1f, "never past the maximum");
        Assert.Greater(_player.transform.up.y, 0.9999f, "only the model leans, not the body that moves and hits");

        yield return Hold(TurnOverFrames, Key.D);
        Assert.AreEqual(0f, LeanToTheRight(), 0.1f, "the lean ends with the turn");

        float left = 0f;
        yield return Hold(20, () => left = Mathf.Min(left, LeanToTheRight()), Key.W);
        Assert.Less(left, -5f, "turning left leans to the left");
    }

    [UnityTest]
    public IEnumerator SnappingToAnAim_DoesNotLean()
    {
        yield return Hold(1);
        _player.FaceDirection(Vector3.back);

        float most = 0f;
        yield return Hold(20, () => most = Mathf.Max(most, Vector3.Angle(Vector3.up, _model.up)));

        Assert.Less(most, 0.1f, "an attack snapping to its aim is not a running turn");
    }

    [UnityTest]
    public IEnumerator DisablingThePlayerMidTurn_StandsTheModelUp()
    {
        yield return Hold(TurnOverFrames, Key.W);
        yield return Hold(6, Key.D);
        Assert.Greater(LeanToTheRight(), 1f, "the turn has to be leaning for this to mean anything");

        _player.enabled = false;
        yield return Hold(2);

        Assert.AreEqual(0f, LeanToTheRight(), 0.1f, "the shop disables the player: the model must not stay tilted");
    }

    [UnityTest]
    public IEnumerator ResetToIdle_DropsPendingTurnAndDiagonal()
    {
        yield return Hold(1);
        _player.Locomotion.UpdateFromInput(new Vector2(1f, 1f));
        _player.Locomotion.UpdateFromInput(Vector2.right);
        _player.Locomotion.ResetToIdle();
        _player.Locomotion.UpdateFromInput(Vector2.zero);

        yield return Hold(TurnOverFrames);

        AssertFaces(Vector3.forward, "a reset must discard both the pending turn and released diagonal");
    }

    // ---- helpers ------------------------------------------------------------------------------

    /// <summary>Degrees the model tips to its own right (negative = left).</summary>
    private float LeanToTheRight() => Mathf.Asin(Mathf.Clamp(-_model.right.y, -1f, 1f)) * Mathf.Rad2Deg;

    private IEnumerator Hold(int frames, System.Action eachFrame, params Key[] keys)
    {
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));
        for (int i = 0; i < frames; i++)
        {
            yield return null;
            eachFrame();
        }
    }

    /// <summary>Holds exactly these keys (none = all released) for some frames of game logic.</summary>
    private IEnumerator Hold(int frames, params Key[] keys)
    {
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));
        for (int i = 0; i < frames; i++) yield return null;
    }

    private void AssertFaces(Vector3 expected, string message) =>
        Assert.Less(Vector3.Angle(expected, _player.transform.forward), 1f, $"{message} (expected {expected}, got {_player.transform.forward})");

    /// <summary>
    /// A player with only what moving needs: a character controller, a config with no gravity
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

        _model = new GameObject("Model").transform;
        _model.SetParent(go.transform, false);
        _model.gameObject.AddComponent<ModelTurnSmoother>();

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
