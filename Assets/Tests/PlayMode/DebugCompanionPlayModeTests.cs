using System.Collections;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

/// <summary>
/// End-to-end PlayMode tests driving the real game through <see cref="DebugCompanionServer"/>'s
/// local HTTP endpoints (GET /, GET /api/state, POST /api/action).
/// </summary>
public class DebugCompanionPlayModeTests
{
    private const string MapScene = "Assets/_Game/Scenes/_MapScene.unity";
    private DebugCompanionServer _server;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        LogAssert.ignoreFailingMessages = true;
        AsyncOperation load = EditorSceneManager.LoadSceneAsyncInPlayMode(
            MapScene, new LoadSceneParameters(LoadSceneMode.Single));
        while (!load.isDone) yield return null;
        yield return null;

        if (PlayerStatsManager.Instance != null) PlayerStatsManager.Instance.ResetAllThePlayerStats();
        _server = DebugCompanionServer.StartServer(17777);
        Assert.IsTrue(_server != null && _server.IsRunning, "companion HTTP server started");
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        DebugCompanionServer.StopServer();
        _server = null;
        Time.timeScale = 1f;
        if (PlayerStatsManager.Instance != null) PlayerStatsManager.Instance.ResetAllThePlayerStats();
        if (SceneController.Instance != null) SceneController.Instance.UnloadLevel();
        yield return null;
    }

    [UnityTest]
    public IEnumerator RootEndpoint_ServesCompanionHtml_AndStateJson()
    {
        string html = null;
        yield return HttpGet(_server.Url, body => html = body);
        StringAssert.Contains("Spectracle Debug", html);
        StringAssert.Contains("/api/action", html);

        string json = null;
        yield return HttpGet(_server.Url + "api/state", body => json = body);
        StringAssert.Contains("\"hasMap\":true", json);
        StringAssert.Contains("\"canJumpRooms\":true", json);
    }

    [UnityTest]
    public IEnumerator HttpActions_JumpRoom_SpawnStatue_ToggleItem_AndTunePlayerLive()
    {
        // 1. Jump into Empty test room via HTTP
        yield return HttpPost(_server.Url + "api/action", "{\"type\":\"jumpRoom\",\"name\":\"Empty\",\"row\":0,\"scene\":0,\"layout\":\"\"}");
        yield return WaitUntil(() =>
        {
            Player found = Object.FindFirstObjectByType<Player>();
            return found != null && !found.InputLocked;
        }, 10f);

        Player player = Object.FindFirstObjectByType<Player>();
        Assert.IsNotNull(player, "Empty test room loaded with a player");

        // 2. Spawn an enemy via HTTP in Statue mode
        yield return HttpPost(_server.Url + "api/action", "{\"type\":\"spawnEnemy\",\"name\":\"Card_Soldier\",\"count\":1,\"number\":4}");
        yield return new WaitForSeconds(0.2f);
        Enemy spawned = Object.FindObjectsByType<Enemy>(FindObjectsSortMode.None).FirstOrDefault();
        Assert.IsNotNull(spawned, "Card_Soldier spawned in front of player");
        Assert.IsTrue(EnemyDebugGroup.IsTestEnemy(spawned));
        Assert.IsFalse(spawned.DropsLoot);

        // 3. Toggle an item via HTTP
        string itemName = _server.State.Catalog.items[0].name;
        yield return HttpPost(_server.Url + "api/action", "{\"type\":\"toggleItem\",\"name\":\"" + itemName + "\",\"flag\":true}");
        Assert.IsTrue(PlayerStatsManager.Instance.HasPowerUp(_server.State.Catalog.items[0]), "item applied via HTTP");

        // 4. Live-tune player speed via HTTP while keeping a +50% speed item bonus intact
        PlayerStatsManager.Instance.MoreSpeedPercentage(0.5f);
        yield return HttpPost(_server.Url + "api/action", "{\"type\":\"setPlayerField\",\"asset\":\"PlayerConfig\",\"field\":\"speed\",\"value\":\"12\"}");
        Assert.AreEqual(18f, player.speed, 0.01f, "speed base changed to 12 while keeping +50% bonus");

        // 5. Export player tuning JSON via HTTP
        string exportResp = null;
        yield return HttpPost(_server.Url + "api/action", "{\"type\":\"exportPlayerTuning\"}", body => exportResp = body);
        StringAssert.Contains("\"ok\":true", exportResp);
        StringAssert.Contains("PlayerConfig", exportResp);

        // 6. Undo player tuning via HTTP
        yield return HttpPost(_server.Url + "api/action", "{\"type\":\"undoPlayerTuning\",\"asset\":\"PlayerConfig\"}");
        Assert.AreNotEqual(18f, player.speed, "speed restored by undo");

        // 7. Apply a specific layout via HTTP while in Empty room
        GameObject pickedLayout = SceneController.Instance.Layouts.Last();
        yield return HttpPost(_server.Url + "api/action",
            "{\"type\":\"applyLayout\",\"row\":0,\"scene\":0,\"layout\":\"" + pickedLayout.name + "\"}");
        yield return WaitUntil(() =>
        {
            Player found = Object.FindFirstObjectByType<Player>();
            return found != null && found != player && !found.InputLocked;
        }, 10f);
        Assert.IsNull(Object.FindFirstObjectByType<WaveManager>(), "applyLayout keeps Empty room mode");
        Assert.IsTrue(
            Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Any(t => t.name.StartsWith(pickedLayout.name)),
            $"spawned layout {pickedLayout.name} via HTTP");

        // 8. Pause and speed via HTTP
        yield return HttpPost(_server.Url + "api/action", "{\"type\":\"setSpeed\",\"number\":0.5}");
        Assert.AreEqual(0.5f, Time.timeScale, 0.01f);
        yield return HttpPost(_server.Url + "api/action", "{\"type\":\"setPaused\",\"flag\":true}");
        Assert.AreEqual(0f, Time.timeScale, 0.01f);
        yield return HttpPost(_server.Url + "api/action", "{\"type\":\"setPaused\",\"flag\":false}");
        Assert.AreEqual(0.5f, Time.timeScale, 0.01f);
    }

    [UnityTest]
    public IEnumerator RemoteDevice_RequiresFourDigitPin_AndBannerAndServerToggleCleanly()
    {
        Assert.AreEqual(4, _server.Pin.Length);

        // Banner is permanently visible as soon as the server is running.
        Assert.IsTrue(_server.IsBannerVisible);
        StringAssert.Contains(_server.Pin, _server.BannerText);
        StringAssert.Contains(_server.LanUrl, _server.BannerText);

        // F11 hides and shows the banner without stopping the server.
        _server.ToggleBanner();
        Assert.IsFalse(_server.IsBannerVisible);
        Assert.IsTrue(_server.IsRunning);
        _server.ToggleBanner();
        Assert.IsTrue(_server.IsBannerVisible);

        // Simulate a remote device (non-loopback) hitting the server.
        _server.RequirePinEvenForLocal = true;
        try
        {
            // Root HTML stays reachable so the phone renders the PIN prompt.
            yield return HttpGet(_server.Url);

            // Missing PIN -> 401
            using (UnityWebRequest noPin = UnityWebRequest.Get(_server.Url + "api/state"))
            {
                yield return noPin.SendWebRequest();
                Assert.AreEqual(401, noPin.responseCode, "remote request without PIN must be rejected");
            }

            // Wrong PIN -> 401
            using (UnityWebRequest wrongPin = UnityWebRequest.Get(_server.Url + "api/state"))
            {
                wrongPin.SetRequestHeader("X-Debug-Pin", "0000");
                yield return wrongPin.SendWebRequest();
                Assert.AreEqual(401, wrongPin.responseCode, "remote request with wrong PIN must be rejected");
            }

            // Correct PIN header -> 200
            using (UnityWebRequest rightPin = UnityWebRequest.Get(_server.Url + "api/state"))
            {
                rightPin.SetRequestHeader("X-Debug-Pin", _server.Pin);
                yield return rightPin.SendWebRequest();
                Assert.AreEqual(200, rightPin.responseCode, "remote request with valid PIN succeeds");
                StringAssert.Contains("\"hasMap\":true", rightPin.downloadHandler.text);
            }
        }
        finally
        {
            _server.RequirePinEvenForLocal = false;
        }

        // F12 closes the server and hides the banner, then reopens cleanly with a new PIN.
        _server.ToggleServer(openBrowserOnStart: false);
        Assert.IsFalse(_server.IsRunning);
        Assert.IsFalse(_server.IsBannerVisible);
        Assert.IsNull(_server.QrTexture);

        _server.ToggleServer(openBrowserOnStart: false);
        Assert.IsTrue(_server.IsRunning);
        Assert.IsTrue(_server.IsBannerVisible);
        Assert.AreEqual(4, _server.Pin.Length);
        Assert.IsNotNull(_server.QrTexture);
        StringAssert.Contains("?pin=" + _server.Pin, _server.QrUrl);

        // /api/qr serves a valid PNG image.
        using (UnityWebRequest qrReq = UnityWebRequest.Get(_server.Url + "api/qr"))
        {
            yield return qrReq.SendWebRequest();
            Assert.AreEqual(200, qrReq.responseCode);
            byte[] data = qrReq.downloadHandler.data;
            Assert.Greater(data.Length, 100);
            Assert.AreEqual(0x89, data[0]);
            Assert.AreEqual(0x50, data[1]);
        }

        yield return HttpGet(_server.Url + "api/state");
    }

    [UnityTest]
    public IEnumerator EnsureHost_StartsOffByDefault_UntilToggledOn()
    {
        DebugCompanionServer.StopServer();
        yield return null;

        DebugCompanionServer host = DebugCompanionServer.EnsureHost(17778);
        Assert.IsFalse(host.IsRunning, "server must stay off by default until F12");
        Assert.IsFalse(host.IsBannerVisible);

        host.ToggleServer(openBrowserOnStart: false);
        Assert.IsTrue(host.IsRunning);
        Assert.IsTrue(host.IsBannerVisible);
        Assert.IsNotNull(host.QrTexture);
        _server = host;
    }

    private static IEnumerator HttpGet(string url, System.Action<string> onBody = null)
    {
        using (UnityWebRequest req = UnityWebRequest.Get(url))
        {
            yield return req.SendWebRequest();
            Assert.AreEqual(UnityWebRequest.Result.Success, req.result, req.error);
            onBody?.Invoke(req.downloadHandler.text);
        }
    }

    private static IEnumerator HttpPost(string url, string json, System.Action<string> onBody = null)
    {
        using (var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
        {
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            yield return req.SendWebRequest();
            Assert.AreEqual(UnityWebRequest.Result.Success, req.result, req.error);
            onBody?.Invoke(req.downloadHandler.text);
        }
    }

    private static IEnumerator WaitUntil(System.Func<bool> condition, float seconds)
    {
        for (float end = Time.realtimeSinceStartup + seconds; !condition() && Time.realtimeSinceStartup < end;)
            yield return null;
    }
}
