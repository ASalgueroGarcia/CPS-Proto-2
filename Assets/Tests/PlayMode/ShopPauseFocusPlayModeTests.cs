using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.TestTools;

/// <summary>
/// Pausing while the in-run shop is open must give the pause menu the focus: the shop cleared the
/// UI selection every frame on mouse, so its Resume button never lit up.
/// </summary>
public class ShopPauseFocusPlayModeTests
{
    private const string ShopPrefabPath = "Assets/_Game/Rooms/ShopPrefabMain.prefab";
    private const string UiPrefabPath = "Assets/_Game/Prefabs/UI/UI.prefab";

    private SaveService _previousSave;
    private SettingsService _previousSettings;
    private RunSession _previousRun;
    private IGameFlow _previousFlow;
    private GameObject _eventSystem;
    private GameObject _shop;
    private GameObject _ui;
    private string _folder;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        _previousSave = Services.Save;
        _previousSettings = Services.Settings;
        _previousRun = Services.Run;
        _previousFlow = Services.Flow;

        _folder = Path.GetFullPath("Logs/ShopPauseFocus-" + System.Guid.NewGuid());
        var store = new JsonFileStore(_folder);
        var settings = new SettingsService(store);
        settings.Load();
        var save = new SaveService(store);
        Services.Install(save, settings, new RunSession(save));
        Services.RegisterFlow(new FakeFlow());

        if (EventSystem.current == null)
        {
            _eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }
        if (UIManager.Instance == null)
        {
            GameObject uiPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(UiPrefabPath);
            Assert.IsNotNull(uiPrefab, UiPrefabPath);
            _ui = Object.Instantiate(uiPrefab);
            yield return null;
        }

        GameObject shopPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(ShopPrefabPath);
        Assert.IsNotNull(shopPrefab, ShopPrefabPath);
        _shop = Object.Instantiate(shopPrefab);
        yield return new WaitForSecondsRealtime(0.3f);
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (UIManager.Instance != null) UIManager.Instance.Resume();
        Time.timeScale = 1f;
        if (_shop != null) Object.Destroy(_shop);
        if (_ui != null) Object.Destroy(_ui);
        if (_eventSystem != null) Object.Destroy(_eventSystem);
        Services.Install(_previousSave, _previousSettings, _previousRun);
        Services.RegisterFlow(_previousFlow);
        yield return null;
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    [UnityTest]
    public IEnumerator PausingOverAnOpenShop_ClosesTheShop_AndKeepsResumeSelected()
    {
        ShopManager shop = _shop.GetComponentInChildren<ShopManager>(true);
        Assert.IsNotNull(shop);

        shop.OpenShop();
        yield return null;
        Assert.IsTrue(shop.IsShopOpen, "The shop is open and owns the screen.");

        UIManager.Instance.Pause();
        yield return null;
        yield return null;
        yield return null;

        Assert.IsTrue(UIManager.Instance.IsPaused);
        Assert.IsNull(ShopManager.Open, "The shop closes so it can't clear the pause menu selection.");
        Assert.IsFalse(shop.IsShopOpen);

        Transform resume = UIManager.Instance.transform.Find("PausePanel/Panel/Signs/ButtonList/ResumeBtn");
        Assert.IsNotNull(resume);
        Assert.AreSame(resume.gameObject, EventSystem.current.currentSelectedGameObject, "Resume is selected (lit) on pause.");

        yield return null;
        yield return null;
        Assert.AreSame(resume.gameObject, EventSystem.current.currentSelectedGameObject, "Resume keeps the focus while paused.");

        UIManager.Instance.Resume();
        yield return null;
        Assert.IsFalse(UIManager.Instance.IsPaused);
    }

    private class FakeFlow : IGameFlow
    {
        public void EnterHub() { }
        public void EnterMainMenu() { }
        public void Quit() { }
    }
}
