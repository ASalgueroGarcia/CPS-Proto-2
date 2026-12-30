using NUnit.Framework;

/// <summary>The stage names offered to a new save slot, and how typed names are cleaned.</summary>
public class PerformerNamesTests
{
    [Test]
    public void SuggestedNames_IncludeTheOnesFromTheSpec_AndAllFitTheLimit()
    {
        CollectionAssert.Contains((System.Collections.ICollection)PerformerNames.All, "Harlequin");
        CollectionAssert.Contains((System.Collections.ICollection)PerformerNames.All, "Pierrot");
        CollectionAssert.Contains((System.Collections.ICollection)PerformerNames.All, "Scaramouche");
        CollectionAssert.Contains((System.Collections.ICollection)PerformerNames.All, "Pantalone");

        foreach (string name in PerformerNames.All)
        {
            Assert.LessOrEqual(name.Length, PerformerNames.MaxLength, name);
            Assert.AreEqual(name, PerformerNames.Normalize(name));
        }
    }

    [TestCase(null, "")]
    [TestCase("", "")]
    [TestCase("   ", "")]
    [TestCase("  Pierrot  ", "Pierrot")]
    [TestCase("Pierrot\tStage", "Pierrot Stage")]
    [TestCase("ABCDEFGHIJKLMNOP", "ABCDEFGHIJKLMN")]
    [TestCase("ABCDEFGHIJKLMN   ", "ABCDEFGHIJKLMN")]
    public void Normalize_TrimsAndCutsToFourteenCharacters(string raw, string expected)
    {
        Assert.AreEqual(expected, PerformerNames.Normalize(raw));
    }

    [Test]
    public void Resolve_UsesTheTypedName_OrFallsBackToTheDefault()
    {
        Assert.AreEqual("Pantalone", PerformerNames.Resolve("Pantalone", "Harlequin"));
        Assert.AreEqual("Harlequin", PerformerNames.Resolve("   ", "Harlequin"));
        Assert.AreEqual("Pierrot", PerformerNames.Resolve("", "  Pierrot "));
        Assert.AreEqual("Harlequin", PerformerNames.Resolve("", null), "An empty default still yields a name.");
    }

    [Test]
    public void Reroll_AlwaysReturnsAFreshDefault()
    {
        string first = PerformerNames.RandomDefault();
        CollectionAssert.Contains((System.Collections.ICollection)PerformerNames.All, first);

        for (int i = 0; i < 20; i++)
        {
            string next = PerformerNames.RandomDefaultExcept(first);
            Assert.AreNotEqual(first, next);
            CollectionAssert.Contains((System.Collections.ICollection)PerformerNames.All, next);
        }
    }

    [Test]
    public void LegacySlots_GetTheSameDeterministicDefault()
    {
        for (int slot = 0; slot < SaveService.SlotCount; slot++)
        {
            string expected = PerformerNames.DefaultForSlot(slot);
            Assert.AreEqual(expected, PerformerNames.DefaultForSlot(slot));
            CollectionAssert.Contains((System.Collections.ICollection)PerformerNames.All, expected);
            Assert.AreNotEqual(PerformerNames.DefaultForSlot((slot + 1) % SaveService.SlotCount), expected,
                "Each of the three slots gets a different default.");
        }
    }
}
