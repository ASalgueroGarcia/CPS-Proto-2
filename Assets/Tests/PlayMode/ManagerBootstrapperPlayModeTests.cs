using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// Play Mode starts in the test runner's empty scene, which has none of the managers MainMenu
/// brings: the bootstrapper must have spawned them, and they must survive loading a room scene.
/// </summary>
public class ManagerBootstrapperPlayModeTests
{
    [UnityTest]
    public IEnumerator TheEssentialManagers_ExistWithoutMainMenu_AndSurviveARoomScene()
    {
        yield return null;

        Assert.IsNotNull(SoundManager.Instance, "SoundManager");
        Assert.IsNotNull(AudioManager.Instance, "AudioManager");
        Assert.IsNotNull(UIManager.Instance, "UIManager");
        Assert.IsTrue(HasStatsManager(), "PlayerStatsManager");

        var load = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
            "Assets/_Game/Scenes/SetScene.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        while (!load.isDone) yield return null;
        yield return null;

        Assert.IsNotNull(SoundManager.Instance, "SoundManager after SetScene");
        Assert.IsNotNull(UIManager.Instance, "UIManager after SetScene");
        Assert.IsTrue(HasStatsManager(), "PlayerStatsManager after SetScene");
        Assert.AreEqual(1, Object.FindObjectsByType<UIManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length, "one UI");
    }

    // PlayerStatsManager lives in the Shop assembly, which this test assembly does not reference.
    private static bool HasStatsManager()
    {
        foreach (MonoBehaviour behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            if (behaviour.GetType().Name == "PlayerStatsManager") return true;
        return false;
    }
}
