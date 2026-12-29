using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

/// <summary>
/// Return to map from a cleared room: goes to the map instead of loading the node's next room,
/// keeps the node resumable at that next room, and banks Buttons still on the floor.
/// </summary>
public class MapReturnToMapPlayModeTests
{
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

    private SaveService _previousSave;
    private SettingsService _previousSettings;
    private RunSession _previousRun;
    private IGameFlow _previousFlow;
    private string _folder;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        _previousSave = Services.Save;
        _previousSettings = Services.Settings;
        _previousRun = Services.Run;
        _previousFlow = Services.Flow;

        _folder = Path.GetFullPath("Logs/MapReturnToMap-" + System.Guid.NewGuid());
        var store = new JsonFileStore(_folder);
        var settings = new SettingsService(store);
        settings.Load();
        var save = new SaveService(store);
        save.SelectSlot(0, "Pantalone");
        save.Save();
        Services.Install(save, settings, new RunSession(save));
        Services.RegisterFlow(new FakeFlow());

        SceneManager.LoadScene("_MapScene");
        yield return new WaitForSecondsRealtime(1.0f);
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        Time.timeScale = 1f;
        Services.Install(_previousSave, _previousSettings, _previousRun);
        Services.RegisterFlow(_previousFlow);
        yield return null;
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    [UnityTest]
    public IEnumerator ReturnToMap_LoadsNoNextRoom_KeepsTheNodeResumable_AndBanksFloorButtons()
    {
        MapBehaviour map = Object.FindFirstObjectByType<MapBehaviour>();
        Assert.IsNotNull(map);

        Node node = null;
        foreach (Node candidate in Object.FindObjectsByType<Node>(FindObjectsSortMode.None))
        {
            if (candidate.TryGetComponent(out Button button) && button.interactable)
            {
                node = candidate;
                break;
            }
        }
        Assert.IsNotNull(node, "The map has an available node.");

        node.GetComponent<Button>().onClick.Invoke();
        for (float t = 0f; t < 5f && !SceneManager.GetSceneByName("SetScene").isLoaded; t += Time.unscaledDeltaTime) yield return null;
        Assert.IsTrue(SceneManager.GetSceneByName("SetScene").isLoaded, "Entering the node loads its first room.");
        yield return null;
        yield return null;

        var rooms = (IList)typeof(MapBehaviour).GetField("rooms", Private).GetValue(map);
        Assert.GreaterOrEqual(rooms.Count, 2, "The starting node has more than one room.");
        Assert.AreEqual(0, map.CurrentRoomIndex);

        WaveManager waves = Object.FindFirstObjectByType<WaveManager>(FindObjectsInactive.Include);
        Assert.IsNotNull(waves, "The room has a WaveManager.");

        var coinObject = new GameObject("ReturnToMapProbeCoin");
        Coin coin = coinObject.AddComponent<Coin>();
        typeof(WaveManager).GetMethod("TrackCoin", Private).Invoke(waves, new object[] { coinObject });
        int coinsBefore = PlayerStatsManager.Instance.CurrentCoins;

        typeof(MapBehaviour).GetField("roomCompleted", Private).SetValue(map, true);

        map.ReturnToMap();

        Assert.AreEqual(coinsBefore + 1, PlayerStatsManager.Instance.CurrentCoins, "The Button on the floor is banked before the room unloads.");
        Assert.AreEqual(1, map.CurrentRoomIndex, "The node keeps its progress for the next room.");
        Assert.IsNotNull(typeof(MapBehaviour).GetField("entered", Private).GetValue(map), "The node stays current so it can be resumed.");

        for (float t = 0f; t < 3f && SceneManager.GetSceneByName("SetScene").isLoaded; t += Time.unscaledDeltaTime) yield return null;
        Assert.IsFalse(SceneManager.GetSceneByName("SetScene").isLoaded, "Returning to map unloads the room.");
        yield return null;
        yield return null;
        Assert.IsFalse(SceneManager.GetSceneByName("SetScene").isLoaded, "It does not load the node's next room behind the map.");
        Assert.IsFalse((bool)typeof(MapBehaviour).GetField("roomCompleted", Private).GetValue(map));

        Button nodeButton = node.GetComponent<Button>();
        Assert.IsTrue(nodeButton.interactable, "The current node is clickable to resume.");
        nodeButton.onClick.Invoke();
        for (float t = 0f; t < 5f && !SceneManager.GetSceneByName("SetScene").isLoaded; t += Time.unscaledDeltaTime) yield return null;
        Assert.IsTrue(SceneManager.GetSceneByName("SetScene").isLoaded, "Clicking the node resumes at its next room.");
        Assert.AreEqual(1, map.CurrentRoomIndex);
    }

    [UnityTest]
    public IEnumerator FinishingTheLastRoom_ClearsTheYouAreHereMarker_AndOpensTheNextRow()
    {
        MapBehaviour map = Object.FindFirstObjectByType<MapBehaviour>();
        Node node = null;
        foreach (Node candidate in Object.FindObjectsByType<Node>(FindObjectsSortMode.None))
        {
            if (candidate.TryGetComponent(out Button button) && button.interactable) { node = candidate; break; }
        }
        Assert.IsNotNull(node);

        node.GetComponent<Button>().onClick.Invoke();
        for (float t = 0f; t < 5f && !SceneManager.GetSceneByName("SetScene").isLoaded; t += Time.unscaledDeltaTime) yield return null;
        Assert.IsTrue(SceneManager.GetSceneByName("SetScene").isLoaded);
        yield return null;
        yield return null;

        var rooms = (System.Collections.IList)typeof(MapBehaviour).GetField("rooms", Private).GetValue(map);
        typeof(MapBehaviour).GetField("roomIndex", Private).SetValue(map, rooms.Count - 1);
        typeof(MapBehaviour).GetField("roomCompleted", Private).SetValue(map, true);

        map.LeaveRoom();

        for (float t = 0f; t < 3f && SceneManager.GetSceneByName("SetScene").isLoaded; t += Time.unscaledDeltaTime) yield return null;
        yield return null;

        Assert.IsNull(typeof(MapBehaviour).GetField("entered", Private).GetValue(map), "The finished node is no longer in progress.");
        Assert.IsFalse(node.Label.gameObject.activeSelf, "A finished node must not keep the YOU ARE HERE caption.");
        Assert.IsFalse(node.GetComponent<Button>().interactable, "A finished node is not clickable.");

        bool nextRowAvailable = false;
        foreach (Node candidate in Object.FindObjectsByType<Node>(FindObjectsSortMode.None))
        {
            if (candidate.Row == node.Row + 1 && candidate.GetComponent<Button>().interactable) { nextRowAvailable = true; break; }
        }
        Assert.IsTrue(nextRowAvailable, "Finishing the node opens the next row on the map.");
    }

    private class FakeFlow : IGameFlow
    {
        public void EnterHub() { }
        public void EnterMainMenu() { }
        public void Quit() { }
    }
}
