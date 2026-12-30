using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The Player prefab must carry its own input actions: a player dropped into any scene (a sandbox,
/// a new room) has to move without that scene wiring them up.
/// </summary>
public class PlayerPrefabInputTests
{
    [TestCase("moveAction", "Player/Move")]
    [TestCase("dashAction", "Player/Dash")]
    [TestCase("attackAction", "Player/Attack")]
    [TestCase("specialAttackAction", "Player/Special")]
    public void ThePlayerPrefab_UsesTheProjectInputAsset(string field, string action)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/Player.prefab");
        var reference = (InputActionReference)new SerializedObject(prefab.GetComponent<Player>()).FindProperty(field).objectReferenceValue;

        Assert.IsNotNull(reference, field);
        Assert.IsTrue(EditorUtility.IsPersistent(reference), "a scene-only reference is lost outside that scene");
        Assert.AreEqual(action, reference.action.actionMap.name + "/" + reference.action.name);
    }
}
