using NUnit.Framework;
using UnityEngine;

/// <summary>Unit tests for the Development Build web companion time and catalog logic.</summary>
public class DebugCompanionTests
{
    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
    }

    [Test]
    public void Resolve_RestoresSpeedAfterMenu_AndRespectsPause()
    {
        Assert.AreEqual(0.25f, DebugCompanionTime.Resolve(0.25f, 1f));
        Assert.AreEqual(0f, DebugCompanionTime.Resolve(0.25f, 0f));
        Assert.AreEqual(0.6f, DebugCompanionTime.Resolve(0.25f, 0.6f));
    }

    [Test]
    public void StepFrame_RunsOneFrameAtNormalSpeed_ThenFreezesAgain()
    {
        var time = new DebugCompanionTime();
        time.SetPaused(true);
        Assert.AreEqual(0f, Time.timeScale, 0.001f);

        time.StepFrame();
        Assert.IsTrue(time.Paused);
        Assert.AreEqual(1f, Time.timeScale, 0.001f);

        // First Tick keeps 1x so the frame simulates.
        time.Tick();
        Assert.AreEqual(1f, Time.timeScale, 0.001f);

        // Second Tick freezes back to 0.
        time.Tick();
        Assert.AreEqual(0f, Time.timeScale, 0.001f);
    }

    [Test]
    public void EditorCatalog_LoadsAllItemsEnemiesAndMapConfig()
    {
        DebugCompanionCatalog catalog = DebugCompanionCatalog.Load();
        Assert.IsNotNull(catalog);
        Assert.IsNotEmpty(catalog.items);
        Assert.IsNotEmpty(catalog.enemyPrefabs);
        Assert.IsNotNull(catalog.mapConfig);
    }

    [Test]
    public void WebUiHtml_ContainsAllFourTabsAndPaletteColours()
    {
        string html = DebugCompanionUi.Html;
        StringAssert.Contains("#B8171C", html);
        StringAssert.Contains("#F0E2C6", html);
        StringAssert.Contains("#C79B45", html);
        StringAssert.Contains("pane-items", html);
        StringAssert.Contains("pane-enemies", html);
        StringAssert.Contains("pane-player", html);
        StringAssert.Contains("pane-rooms", html);
        StringAssert.Contains("/api/state", html);
        StringAssert.Contains("/api/action", html);
    }
}
