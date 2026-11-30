using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

/// <summary>
/// Explosions against enemies made of several colliders, and the special-room prop following the
/// player's Interact binding.
/// </summary>
public class EnemyDamageAndRoomPlayModeTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private readonly List<GameObject> _created = new List<GameObject>();

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
        foreach (GameObject go in _created)
        {
            if (go != null) Object.Destroy(go);
        }
        _created.Clear();
    }

    [UnityTest]
    public IEnumerator AnExplosion_DamagesAnEnemyBuiltFromChildColliders_Once()
    {
        // Like the Caterpillar: the Health is on the root, the colliders on its pieces.
        GameObject enemy = New("PiecedEnemy", new Vector3(100f, 0f, 100f));
        Health health = enemy.AddComponent<Health>();
        for (int i = 0; i < 2; i++)
        {
            var piece = new GameObject($"Piece_{i}") { tag = "Enemy" };
            piece.transform.SetParent(enemy.transform, false);
            piece.transform.localPosition = new Vector3(i * 0.5f, 0f, 0f);
            piece.AddComponent<SphereCollider>().isTrigger = true;
        }

        GameObject trapObject = New("Trap", new Vector3(100.5f, 0f, 100f));
        ExplodingTrap trap = trapObject.AddComponent<ExplodingTrap>();
        Set(trap, "explosionRadius", 3f);
        Set(trap, "damageToEnemy", 25f);
        yield return null; // Health.Start() fills the HP

        Physics.SyncTransforms();
        trap.Detonate();

        Assert.AreEqual(75f, health.currentHealth, 0.001f);
    }

    [UnityTest]
    public IEnumerator ASpecialRoomProp_FollowsTheInteractBinding()
    {
        InputSettings.BackgroundBehavior background = InputSystem.settings.backgroundBehavior;
        InputSettings.EditorInputBehaviorInPlayMode editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;

        InputAction interact = InputSystem.actions.FindAction("Player/Interact", true);
        int gamepadBinding = interact.bindings.IndexOf(b => b.path.StartsWith("<Gamepad>/"));
        interact.ApplyBindingOverride(gamepadBinding, "<Gamepad>/buttonSouth");
        Gamepad pad = InputSystem.AddDevice<Gamepad>();
        try
        {
            GameObject prop = New("Prop", new Vector3(200f, 0f, 200f));
            SpecialRoomInteractable interactable = prop.AddComponent<SpecialRoomInteractable>();
            interactable.Configure(SpecialRoomKind.Narrative);
            Set(interactable, "playerInRange", true);
            yield return null;

            InputSystem.QueueStateEvent(pad, new GamepadState(GamepadButton.West));
            yield return null;
            yield return null;
            Assert.IsFalse(interactable.IsUsed, "West is no longer Interact, so it must not use the prop");

            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState(GamepadButton.South));
            yield return null;
            yield return null;
            Assert.IsTrue(interactable.IsUsed, "the rebound Interact button uses the prop");
        }
        finally
        {
            interact.RemoveBindingOverride(gamepadBinding);
            InputSystem.RemoveDevice(pad);
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorBehavior;
        }
    }

    private GameObject New(string name, Vector3 position)
    {
        var go = new GameObject(name);
        go.transform.position = position;
        _created.Add(go);
        return go;
    }

    private static void Set(object target, string field, object value) =>
        target.GetType().GetField(field, Any).SetValue(target, value);
}
