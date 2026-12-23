using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>The rules behind the debug windows (Tools/Debug) that need no running game.</summary>
public class DebugToolsTests
{
    // ---- time bar ---------------------------------------------------------------------------

    [Test]
    public void TheSpeed_ComesBackAfterAMenu_ButAPauseHolds()
    {
        Assert.AreEqual(0.25f, DebugTime.Resolve(0.25f, 1f), "a menu closed and set it to 1");
        Assert.AreEqual(0f, DebugTime.Resolve(0.25f, 0f), "the pause menu stays paused");
        Assert.AreEqual(0.6f, DebugTime.Resolve(0.25f, 0.6f), "a slow motion of the game is not overridden");
    }

    // ---- damage meter -----------------------------------------------------------------------

    [Test]
    public void TheMeter_AddsUpHits_AndMeasuresTheBurst()
    {
        var meter = new EnemyDamageMeter();
        meter.Add(10f, 5f);
        meter.Add(10f, 6f);
        meter.Add(20f, 7f);

        Assert.AreEqual(20f, meter.LastHit);
        Assert.AreEqual(40f, meter.Total);
        Assert.AreEqual(3, meter.Hits);
        Assert.AreEqual(20f, meter.DamagePerSecond, 0.001f, "40 over 2 seconds");
    }

    [Test]
    public void TheMeter_StartsANewBurst_AfterAWait()
    {
        var meter = new EnemyDamageMeter();
        meter.Add(100f, 0f);
        meter.Add(8f, EnemyDamageMeter.BurstGap + 1f);

        Assert.AreEqual(108f, meter.Total);
        Assert.AreEqual(8f, meter.DamagePerSecond, 0.001f, "one hit counts as a second, not as infinite damage");

        meter.Reset();
        Assert.AreEqual(0f, meter.Total);
        Assert.AreEqual(0f, meter.DamagePerSecond);
    }

    // ---- items ------------------------------------------------------------------------------

    [Test]
    public void EveryItem_ShowsUnderAtLeastOneFilter()
    {
        ItemFamily[] families = System.Enum.GetValues(typeof(ItemFamily)).Cast<ItemFamily>().ToArray();
        PowerUpData[] items = AssetDatabase.FindAssets("t:" + nameof(PowerUpData))
            .Select(guid => AssetDatabase.LoadAssetAtPath<PowerUpData>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();

        Assert.IsNotEmpty(items);
        foreach (PowerUpData item in items)
            Assert.IsTrue(families.Any(family => ItemFamilies.Has(item, family)), $"{item.name} is in no family");
    }

    // ---- player -----------------------------------------------------------------------------

    [Test]
    public void ThePlayerPrefab_GivesTheThreeAssets()
    {
        CollectionAssert.AreEquivalent(
            new[] { typeof(PlayerConfig), typeof(PlayerData), typeof(ScissorsWeaponData) },
            PlayerTuning.Assets.Select(asset => asset.GetType()));
    }

    // ---- rooms ------------------------------------------------------------------------------

    [Test]
    public void EveryRoomOfTheWindow_CanBePlanned(
        [Values] RoomChoice choice, [Values(0, MapGrid.LastRow)] int row, [Values(0, 2)] int scene)
    {
        PlannedRoom room = RoomJumper.Plan(choice, row, scene);
        switch (choice)
        {
            case RoomChoice.Elite: Assert.IsTrue(room.IsElite); break;
            case RoomChoice.Jefe: Assert.AreEqual(scene == 2 ? RoomType.Boss : RoomType.MiniBoss, room.Room); break;
            case RoomChoice.Tienda: Assert.AreEqual(RoomType.Shop, room.Room); break;
            case RoomChoice.Vida: Assert.AreEqual(SpecialRoomKind.Health, room.SpecialRoom); break;
            case RoomChoice.Tesoro: Assert.AreEqual(SpecialRoomKind.Treasure, room.SpecialRoom); break;
            case RoomChoice.Descanso: Assert.AreEqual(SpecialRoomKind.Rest, room.SpecialRoom); break;
            case RoomChoice.Trato: Assert.AreEqual(SpecialRoomKind.Deal, room.SpecialRoom); break;
            case RoomChoice.Historia: Assert.AreEqual(SpecialRoomKind.Narrative, room.SpecialRoom); break;
        }
    }
}
