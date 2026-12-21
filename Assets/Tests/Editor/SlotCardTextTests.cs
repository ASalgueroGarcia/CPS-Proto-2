using System.Globalization;
using NUnit.Framework;

/// <summary>What a save slot card says, for every state a slot can be in. Shared by all slot views.</summary>
public class SlotCardTextTests
{
    private static SaveData Progress()
    {
        SaveData data = SaveData.CreateDefault();
        data.performerName = "Scaramouche";
        data.playTimeSeconds = 3900; // 1 h 05 m
        data.scenesCleared[0] = 3;
        data.scenesCleared[1] = 1;
        data.tickets = 24;
        data.bossTickets = 3;
        data.lastSavedUtcTicks = new System.DateTime(2026, 10, 15, 12, 40, 0, System.DateTimeKind.Utc).Ticks;
        return data;
    }

    [Test]
    public void EmptySlot_IsEmpty_AndInvitesThePlayerToTakeThePlace()
    {
        SlotSummary empty = SlotSummary.Empty(1);

        Assert.AreEqual("EMPTY", SlotCardText.Title(empty));
        StringAssert.EndsWith("press to take this place", SlotCardText.Details(empty));
        StringAssert.StartsWith("-", SlotCardText.Details(empty), "A blank writing line sits above the invitation.");
    }

    [Test]
    public void SlotWithProgress_ShowsThePerformer_ActSceneAndTimePlayed()
    {
        SlotSummary summary = SlotSummary.From(0, Progress());

        Assert.AreEqual("Scaramouche", SlotCardText.Title(summary));
        string text = SlotCardText.Details(summary);
        StringAssert.StartsWith("Act II · Scene 2\n1 h 05 m played", text);
        StringAssert.DoesNotContain("Tickets", text, "Currency is off the card on purpose.");
        StringAssert.DoesNotContain("2026", text, "The last-saved date is off the card on purpose.");
        StringAssert.DoesNotContain("READ-ONLY", text);
    }

    [Test]
    public void SlotWithoutAName_ShowsUnknownInsteadOfASlotNumber()
    {
        SaveData data = SaveData.CreateDefault();

        Assert.AreEqual("UNKNOWN", SlotCardText.Title(SlotSummary.From(0, data)));
    }

    [Test]
    public void Strip_IsSelectAtRest_AndSaysWhatTakingTheFocusedCardDoes()
    {
        SlotSummary empty = SlotSummary.Empty(0);
        SlotSummary filled = SlotSummary.From(0, Progress());

        Assert.AreEqual("SELECT", SlotCardText.Strip(empty, false));
        Assert.AreEqual("SELECT", SlotCardText.Strip(filled, false));
        Assert.AreEqual("TAKE THIS PLACE", SlotCardText.Strip(empty, true));
        Assert.AreEqual("TAKE THE STAGE", SlotCardText.Strip(filled, true));
    }

    [Test]
    public void EraseConfirm_NamesThePerformer_AndWhatIsLost()
    {
        string text = SlotCardText.EraseConfirm(SlotSummary.From(0, Progress()));

        StringAssert.StartsWith("ERASE Scaramouche?", text);
        StringAssert.Contains("Tickets", text);
        StringAssert.Contains("upgrades", text);
        StringAssert.Contains("act progress", text);
    }

    [Test]
    public void EraseConfirm_OfAnUnnamedCard_SaysThisCard()
    {
        StringAssert.StartsWith("ERASE THIS CARD?", SlotCardText.EraseConfirm(SlotSummary.Damaged(0)));
    }

    [Test]
    public void DamagedAndLockedSlots_SayDifferentThings()
    {
        StringAssert.StartsWith("DAMAGED SAVE", SlotCardText.Details(SlotSummary.Damaged(0)));
        StringAssert.StartsWith("CAN'T OPEN THIS SAVE", SlotCardText.Details(SlotSummary.Unavailable(0)));
    }

    [Test]
    public void SaveFromANewerBuild_IsMarkedReadOnly()
    {
        StringAssert.EndsWith("READ-ONLY", SlotCardText.Details(SlotSummary.From(0, Progress(), true)));
    }

    [TestCase(0, "0 m")]
    [TestCase(-5, "0 m")]
    [TestCase(59, "0 m")]
    [TestCase(60, "1 m")]
    [TestCase(3599, "59 m")]
    [TestCase(3600, "1 h 00 m")]
    [TestCase(3900, "1 h 05 m")]
    [TestCase(36000, "10 h 00 m")]
    public void PlayTime_IsCompactAndReadable(double seconds, string expected)
    {
        Assert.AreEqual(expected, SlotCardText.FormatPlayTime(seconds));
    }

    [Test]
    public void PlayTime_DoesNotDependOnTheWindowsLanguage()
    {
        CultureInfo before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("es-ES");
            Assert.AreEqual("1 h 05 m", SlotCardText.FormatPlayTime(3900));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }
}
