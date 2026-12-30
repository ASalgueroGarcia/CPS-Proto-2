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
    public void Pin_IsFourDigits_AndOnlyRequiredForRemoteDevices()
    {
        string pin = DebugCompanionServer.GeneratePin();
        Assert.AreEqual(4, pin.Length);
        Assert.IsTrue(int.TryParse(pin, out int n) && n >= 1000 && n <= 9999);

        // Same device (loopback) never requires a PIN.
        Assert.IsTrue(DebugCompanionServer.IsAuthorized(true, null, pin));
        Assert.IsTrue(DebugCompanionServer.IsAuthorized(true, "0000", pin));

        // Remote device requires the exact 4-digit PIN.
        Assert.IsFalse(DebugCompanionServer.IsAuthorized(false, null, pin));
        Assert.IsFalse(DebugCompanionServer.IsAuthorized(false, "0000", pin));
        Assert.IsTrue(DebugCompanionServer.IsAuthorized(false, pin, pin));
    }

    [Test]
    public void QrCode_EncodesLanUrlWithPin_WithValidFinderTimingAndDarkModule()
    {
        bool[,] v1 = DebugQrCode.Encode("http://1.2.3.4/");
        Assert.AreEqual(21, v1.GetLength(0));

        string url = "http://192.168.1.84:7777/?pin=4829";
        bool[,] qr = DebugQrCode.Encode(url);
        int size = qr.GetLength(0);
        Assert.AreEqual(29, size, "34-byte URL fits in QR Version 3 (29x29)");

        // Three 7x7 finder centers are dark, surrounded by light ring and dark border.
        int[] origins = { 0, size - 7 };
        foreach (int r0 in origins)
        {
            foreach (int c0 in origins)
            {
                if (r0 != 0 && c0 != 0) continue; // bottom-right has alignment pattern, not finder
                Assert.IsTrue(qr[r0 + 3, c0 + 3], "finder center is dark");
                Assert.IsFalse(qr[r0 + 1, c0 + 1], "finder inner ring is light");
                Assert.IsTrue(qr[r0, c0], "finder outer border is dark");
            }
        }

        // Fixed dark module and timing pattern.
        Assert.IsTrue(qr[size - 8, 8], "fixed dark module");
        Assert.IsTrue(qr[6, 8] && !qr[6, 9] && qr[6, 10], "horizontal timing alternates");
        Assert.IsTrue(qr[8, 6] && !qr[9, 6] && qr[10, 6], "vertical timing alternates");

        // Texture2D with 4-module quiet zone encodes cleanly to PNG.
        Texture2D tex = DebugQrCode.CreateTexture(url, pixelsPerModule: 4, quietZone: 4);
        try
        {
            Assert.AreEqual((size + 8) * 4, tex.width);
            Assert.AreEqual(tex.width, tex.height);
            byte[] png = tex.EncodeToPNG();
            Assert.Greater(png.Length, 100);
            Assert.AreEqual(0x89, png[0]);
            Assert.AreEqual(0x50, png[1]);
        }
        finally
        {
            Object.DestroyImmediate(tex);
        }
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
        StringAssert.Contains("pinOverlay", html);
        StringAssert.Contains("X-Debug-Pin", html);
        StringAssert.Contains("/api/state", html);
        StringAssert.Contains("/api/action", html);
    }
}
