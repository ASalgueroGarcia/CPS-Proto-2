using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>The decisions of the dialogue system that need no scene, and the assets it ships with.</summary>
public class DialogueRulesTests
{
    private DialogueDatabase _database;

    [SetUp]
    public void SetUp()
    {
        _database = ScriptableObject.CreateInstance<DialogueDatabase>();
        _database.SetEntries(new List<DialogueEntry>
        {
            new DialogueEntry { id = "A", nextId = "B" },
            new DialogueEntry { id = "B", nextId = "YES|NO" },
            new DialogueEntry { id = "YES", nextId = "END" },
            new DialogueEntry { id = "NO" },
            new DialogueEntry { id = "END" },
            new DialogueEntry { id = "LOOP", nextId = "LOOP" }
        });
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(_database);

    [Test]
    public void Skipping_StopsAtTheLineThatOffersChoices()
    {
        var tracker = new DialogueSeenTracker();

        Assert.AreEqual("B", tracker.MarkChainAsSeenUntilChoice("A", _database).id);
        CollectionAssert.AreEquivalent(new[] { "A", "B" }, tracker.ExportSeenIDs(), "the options were not heard");
    }

    [TestCase("YES")]
    [TestCase("LOOP")]
    public void Skipping_WithNoChoiceAhead_ReachesTheEnd(string from)
    {
        Assert.IsNull(new DialogueSeenTracker().MarkChainAsSeenUntilChoice(from, _database));
    }

    // near merchant, near shop, can talk, talked, shop available
    [TestCase(false, false, true, false, true, MerchantAction.None)]
    [TestCase(true, false, true, false, true, MerchantAction.TalkThenShop)]
    [TestCase(false, true, true, false, true, MerchantAction.TalkThenShop)]
    [TestCase(true, false, true, true, true, MerchantAction.Talk)]
    [TestCase(false, true, true, true, true, MerchantAction.Shop)]
    [TestCase(true, true, true, true, true, MerchantAction.Talk)]
    [TestCase(true, false, true, true, false, MerchantAction.Talk)]
    [TestCase(false, true, true, true, false, MerchantAction.None)]
    [TestCase(true, true, false, false, true, MerchantAction.Shop)]
    [TestCase(true, false, false, false, false, MerchantAction.None)]
    public void Merchant_GreetsFirst_ThenThePlaceDecides(bool nearMerchant, bool nearShop, bool canTalk, bool talked, bool shop, MerchantAction expected)
    {
        Assert.AreEqual(expected, MerchantVisitRules.Resolve(nearMerchant, nearShop, canTalk, talked, shop));
    }

    [Test]
    public void Signs_OfTwoCloseSpeakers_AreAWholeBoardApart_AndKeepTheirSides()
    {
        Vector2 merchant = new Vector2(10f, 50f), sarah = new Vector2(60f, 20f);

        Vector2 left = SignLayout.KeepApart(merchant, sarah, 380f, true);
        Vector2 right = SignLayout.KeepApart(sarah, merchant, 380f, false);

        Assert.AreEqual(380f, right.x - left.x, 0.01f);
        Assert.AreEqual(left.y, right.y, "side by side, at the height of the higher one");
    }

    [Test]
    public void Signs_StayWhole_OnScreen()
    {
        Vector2 clamped = SignLayout.Clamp(new Vector2(2000f, -2000f), new Rect(-960f, -540f, 1920f, 1080f), new Vector2(380f, 320f));

        Assert.AreEqual(new Vector2(770f, -380f), clamped);
    }

    [Test]
    public void SeenLines_SurviveTheSaveFile_WithoutDuplicates()
    {
        SaveData.Parse("{\"version\":1,\"seenDialogueIds\":[\"A\",\"\",\"A\",\"B\"]}", out SaveData data);
        CollectionAssert.AreEqual(new[] { "A", "B" }, data.seenDialogueIds);

        SaveData.Parse("{\"version\":1}", out SaveData old);
        Assert.IsEmpty(old.seenDialogueIds, "saves from before the dialogue system still load");
    }

    [Test]
    public void EveryPool_ListsOnlyLinesThatExist()
    {
        var database = AssetDatabase.LoadAssetAtPath<DialogueDatabase>("Assets/_Game/Scripts/Dialogue/DialogueDatabase.asset");
        var ids = new HashSet<string>(database.AllEntries.Select(e => e.id));

        foreach (string guid in AssetDatabase.FindAssets("t:DialoguePool"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            foreach (string id in AssetDatabase.LoadAssetAtPath<DialoguePool>(path).linesIDs)
                Assert.IsTrue(ids.Contains(id), $"{path} lists '{id}', which is not in the database");
        }
    }

    [Test]
    public void EveryOptionOnTheSign_HasOneClickHandler_SoAClickPicksThatOption()
    {
        var sign = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Scripts/Dialogue/ConversationSign.prefab");
        DialogueChoiceSlot[] slots = sign.GetComponentsInChildren<DialogueChoiceSlot>(true);

        Assert.AreEqual(3, slots.Length);
        foreach (DialogueChoiceSlot slot in slots)
            Assert.AreEqual(1, slot.GetComponentsInChildren<DialogueChoiceSlot>(true).Length, "a nested slot swallows the click as option 0");
    }

    [Test]
    public void TheDialogueManager_SpawnsWithTheOtherEssentialManagers()
    {
        EssentialManagers config = Resources.Load<EssentialManagers>(EssentialManagers.ResourcePath);
        GameObject manager = config.Prefabs.Single(p => p != null && p.GetComponent<DialogueManager>() != null);

        Assert.IsNotNull(manager.GetComponent<GameManager>());
        Assert.IsNotNull(manager.GetComponent<DialogueInput>());
        Assert.IsNotNull(manager.GetComponentInChildren<ConversationUIController>(true));
    }
}
