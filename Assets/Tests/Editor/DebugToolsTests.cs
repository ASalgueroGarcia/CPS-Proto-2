using System.Collections.Generic;
using System.IO;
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

    [Test]
    public void ItemBuilds_AreSavedInUserSettings()
    {
        string file = Path.GetFullPath("UserSettings/DebugItemBuilds.asset");
        byte[] originalFile = File.Exists(file) ? File.ReadAllBytes(file) : null;
        ItemBuildStore store = ItemBuildStore.instance;
        var originalBuilds = new List<ItemBuildStore.ItemBuild>(store.builds);
        const string name = "DebugToolsTests build";

        try
        {
            PowerUpData item = AssetDatabase.FindAssets("t:" + nameof(PowerUpData))
                .Select(guid => AssetDatabase.LoadAssetAtPath<PowerUpData>(AssetDatabase.GUIDToAssetPath(guid)))
                .First(found => found != null);

            store.Put(name, new[] { item });
            Assert.IsTrue(File.Exists(file), "saved under UserSettings");
            StringAssert.Contains(name, File.ReadAllText(file));

            ItemBuildStore.ItemBuild saved = store.builds.Single(build => build.name == name);
            CollectionAssert.AreEqual(new[] { item }, ItemBuildStore.ItemsOf(saved));

            store.Delete(saved);
            StringAssert.DoesNotContain(name, File.ReadAllText(file), "delete is saved too");
        }
        finally
        {
            store.builds.Clear();
            store.builds.AddRange(originalBuilds);
            if (originalFile != null) File.WriteAllBytes(file, originalFile);
            else if (File.Exists(file)) File.Delete(file);
        }
    }

    // ---- enemies ----------------------------------------------------------------------------

    [Test]
    public void SavingAnEnemy_WritesTheChangedNumbersToItsPrefab()
    {
        const string folder = "Assets/__DebugToolsTestsTmp";
        const string source = "Assets/_Game/Prefabs/Enemies/Card_Soldier.prefab";
        string copyPath = folder + "/Card_Soldier.prefab";

        if (AssetDatabase.IsValidFolder(folder)) AssetDatabase.DeleteAsset(folder);
        AssetDatabase.CreateFolder("Assets", "__DebugToolsTestsTmp");
        try
        {
            Assert.IsTrue(AssetDatabase.CopyAsset(source, copyPath), "prefab copied");
            GameObject copy = AssetDatabase.LoadAssetAtPath<GameObject>(copyPath);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(copy);
            Enemy enemy = instance.GetComponent<Enemy>();
            float before = enemy.Settings.speed;

            enemy.Settings.speed = before + 3f;
            Assert.Greater(EnemyPrefabSaver.SaveToPrefab(enemy, copy), 0, "the changed field is found");

            GameObject saved = AssetDatabase.LoadAssetAtPath<GameObject>(copyPath);
            Assert.AreEqual(before + 3f, saved.GetComponent<Enemy>().Settings.speed, 0.001f, "saved on disk");
            Object.DestroyImmediate(instance);
        }
        finally
        {
            AssetDatabase.DeleteAsset(folder);
        }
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
            case RoomChoice.Boss: Assert.AreEqual(scene == 2 ? RoomType.Boss : RoomType.MiniBoss, room.Room); break;
            case RoomChoice.Shop: Assert.AreEqual(RoomType.Shop, room.Room); break;
            case RoomChoice.Health: Assert.AreEqual(SpecialRoomKind.Health, room.SpecialRoom); break;
            case RoomChoice.Treasure: Assert.AreEqual(SpecialRoomKind.Treasure, room.SpecialRoom); break;
            case RoomChoice.Rest: Assert.AreEqual(SpecialRoomKind.Rest, room.SpecialRoom); break;
            case RoomChoice.Deal: Assert.AreEqual(SpecialRoomKind.Deal, room.SpecialRoom); break;
            case RoomChoice.Narrative: Assert.AreEqual(SpecialRoomKind.Narrative, room.SpecialRoom); break;
        }
    }
}
