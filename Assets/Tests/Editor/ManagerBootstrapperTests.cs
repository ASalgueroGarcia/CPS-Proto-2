using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class ManagerBootstrapperTests
{
    private const string AudioPrefabPath = "Assets/_Game/Prefabs/Managers/Manager_Audio.prefab";

    private GameObject spawned;

    [TearDown]
    public void TearDown()
    {
        if (spawned != null) Object.DestroyImmediate(spawned);
    }

    [Test]
    public void TheConfig_LoadsFromResources_AndListsTheAudioManagers()
    {
        EssentialManagers config = Resources.Load<EssentialManagers>(EssentialManagers.ResourcePath);

        Assert.IsNotNull(config);
        GameObject audio = config.Prefabs.Single(p => p != null && p.GetComponent<SoundManager>() != null);
        Assert.IsNotNull(audio.GetComponent<AudioManager>());
    }

    [Test]
    public void TheConfig_ListsTheUI_WithItsStatsManager_AndAPauseActionFromTheInputAsset()
    {
        EssentialManagers config = Resources.Load<EssentialManagers>(EssentialManagers.ResourcePath);

        GameObject ui = config.Prefabs.Single(p => p != null && p.GetComponent<UIManager>() != null);
        Assert.IsNotNull(ui.GetComponent("PlayerStatsManager"), "coins and health pickups need it");

        Object pause = new SerializedObject(ui.GetComponent<UIManager>()).FindProperty("pauseAction").objectReferenceValue;
        Assert.IsNotNull(pause, "without it the spawned UI cannot pause");
        Assert.IsTrue(EditorUtility.IsPersistent(pause), "a scene-only reference would be lost in the prefab");
    }

    [Test]
    public void TheAudioPrefab_ListsEveryLibrary()
    {
        string prefab = File.ReadAllText(AudioPrefabPath);

        foreach (string guid in AssetDatabase.FindAssets("t:SoundLibrary", new[] { "Assets/_Game/Data/Audio/Libraries" }))
            StringAssert.Contains(guid, prefab, AssetDatabase.GUIDToAssetPath(guid));
    }

    [Test]
    public void AManager_CountsAsPresent_OnlyOnceTheSceneHoldsOneOfItsComponents()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AudioPrefabPath);
        Assume.That(Object.FindAnyObjectByType<SoundManager>(FindObjectsInactive.Include), Is.Null);
        Assume.That(Object.FindAnyObjectByType<AudioManager>(FindObjectsInactive.Include), Is.Null);

        Assert.IsFalse(ManagerBootstrapper.IsPresent(prefab), "the prefab asset itself is not in the scene");

        // Edit mode: no Awake runs, so the component just sits there.
        spawned = new GameObject("SceneAudio", typeof(AudioManager));
        Assert.IsTrue(ManagerBootstrapper.IsPresent(prefab), "any root component of the prefab is enough");
    }
}
