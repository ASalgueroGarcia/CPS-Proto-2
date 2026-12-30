using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class SoundLibraryTests
{
    private const string Folder = "Assets/_Game/Data/Audio/Libraries";

    private static SoundLibrary[] Libraries() => AssetDatabase.FindAssets("t:SoundLibrary", new[] { Folder })
        .Select(guid => AssetDatabase.LoadAssetAtPath<SoundLibrary>(AssetDatabase.GUIDToAssetPath(guid)))
        .ToArray();

    private static SoundLibrary.Sound Row(SoundId id) =>
        Libraries().SelectMany(l => l.Sounds).Single(s => s.id == id);

    [Test]
    public void EveryGameSound_HasExactlyOneRow()
    {
        SoundId[] expected = Enum.GetValues(typeof(SoundId)).Cast<SoundId>().Where(id => id != SoundId.None).ToArray();
        SoundLibrary.Sound[] rows = Libraries().SelectMany(l => l.Sounds).ToArray();

        CollectionAssert.AreEquivalent(expected, rows.Select(r => r.id).ToArray());
        Assert.AreEqual(rows.Length, rows.Select(r => r.name).Distinct().Count(), "row names are unique");
    }

    [Test]
    public void TheMainMenuAudioManager_ListsEveryLibrary()
    {
        string scene = File.ReadAllText("Assets/_Game/Scenes/MainMenu.unity");

        foreach (string guid in AssetDatabase.FindAssets("t:SoundLibrary", new[] { Folder }))
            StringAssert.Contains(guid, scene, AssetDatabase.GUIDToAssetPath(guid));
    }

    [TestCase(SoundId.PlayerDash, 3)]
    [TestCase(SoundId.PlayerSwing, 2)]
    [TestCase(SoundId.PlayerFinisher, 1)]
    [TestCase(SoundId.PlayerHurt, 1)]
    [TestCase(SoundId.Explosion, 1)]
    [TestCase(SoundId.RabbitHit, 1)]
    [TestCase(SoundId.CaterpillarDeath, 1)]
    [TestCase(SoundId.CoinPickUp, 1)]
    [TestCase(SoundId.ShopPurchase, 1)]
    [TestCase(SoundId.TicketPress, 1)]
    [TestCase(SoundId.WoodPress, 1)]
    [TestCase(SoundId.PauseNoise, 1)]
    public void TheSoundsThatPrefabsUsedToHold_AreInTheLibraries(SoundId id, int clips)
    {
        SoundLibrary.Sound row = Row(id);
        int filled = (row.clip != null ? 1 : 0) + row.moreClips.Count(c => c != null);

        Assert.AreEqual(clips, filled, row.name);
    }

    [Test]
    public void NoGameplayScript_KeepsAClipOfItsOwn()
    {
        // The library classes behind the libraries may hold clips; prefab scripts must not.
        var allowed = new[] { typeof(SoundLibrary), typeof(AudioManager) };
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        var offenders = TypeCache.GetTypesDerivedFrom<MonoBehaviour>()
            .Where(t => !allowed.Contains(t) && (t.Assembly.GetName().Name.StartsWith("Spectracle.") && !t.Assembly.GetName().Name.Contains("Tests")
                                                  || t.Assembly.GetName().Name == "Assembly-CSharp"))
            .SelectMany(t => t.GetFields(fields)
                .Where(f => (f.IsPublic || f.GetCustomAttribute<SerializeField>() != null)
                            && (f.FieldType == typeof(AudioClip) || f.FieldType == typeof(AudioClip[]) || f.FieldType == typeof(System.Collections.Generic.List<AudioClip>)))
                .Select(f => $"{t.Name}.{f.Name}"))
            .ToArray();

        CollectionAssert.IsEmpty(offenders, "move these into Data/Audio/Libraries");
    }

    [Test]
    public void ABlankRow_HasNothingToPlay()
    {
        var row = new SoundLibrary.Sound();

        Assert.IsNull(row.First);
        Assert.IsNull(row.Pick());
    }
}
