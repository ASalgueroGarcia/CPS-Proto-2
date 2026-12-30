using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

public class DialogueSheetTests
{
    private const string Header = "ID,Type,Speaker,Next_ID,EN,ES\r\n";

    [TestCase("https://docs.google.com/spreadsheets/d/1Ab_c-9/edit?gid=42#gid=42", "https://docs.google.com/spreadsheets/d/1Ab_c-9/export?format=csv&gid=42")]
    [TestCase("  https://docs.google.com/spreadsheets/d/1Ab_c-9/edit#gid=7 ", "https://docs.google.com/spreadsheets/d/1Ab_c-9/export?format=csv&gid=7")]
    [TestCase("https://docs.google.com/spreadsheets/u/1/d/1Ab_c-9/edit", "https://docs.google.com/spreadsheets/d/1Ab_c-9/export?format=csv")]
    [TestCase("https://docs.google.com/spreadsheets/d/1Ab_c-9/edit?usp=sharing", "https://docs.google.com/spreadsheets/d/1Ab_c-9/export?format=csv")]
    public void Link_BecomesCsvDownload(string link, string expected)
    {
        Assert.IsTrue(GoogleSheetLink.TryGetCsvUrl(link, out string url));
        Assert.AreEqual(expected, url);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("https://example.com/spreadsheets/d/1Ab/edit")]
    [TestCase("https://docs.google.com/document/d/1Ab/edit")]
    [TestCase("https://docs.google.com/spreadsheets/d/e/2PACX-1/pubhtml")]
    public void Link_ThatIsNotASheet_IsRejected(string link)
    {
        Assert.IsFalse(GoogleSheetLink.TryGetCsvUrl(link, out _));
    }

    [Test]
    public void Csv_KeepsCommasQuotesAndLineBreaksInsideCells()
    {
        List<List<string>> rows = DialogueCsv.Parse("a,\"b, \"\"c\"\"\",\"d\r\ne\"\r\nf,,");

        Assert.AreEqual(2, rows.Count);
        CollectionAssert.AreEqual(new[] { "a", "b, \"c\"", "d\ne" }, rows[0]);
        CollectionAssert.AreEqual(new[] { "f", "", "" }, rows[1]);
    }

    [Test]
    public void Csv_UnclosedQuote_Throws()
    {
        Assert.Throws<System.FormatException>(() => DialogueCsv.Parse("a,\"b\r\nc,d"));
    }

    [Test]
    public void Read_ValidSheet_ReturnsEntries()
    {
        var result = DialogueSheetReader.Read("\uFEFF" + Header +
            "A,Conversation,Merchant,C1|C2,Hi,¡Está aquí!\r\n" +
            ",,,,,\r\n" +
            "C1,Choice,Sarah,,Yes,\r\n" +
            "C2,Choice,Sarah,A,No,\r\n");

        CollectionAssert.IsEmpty(result.Errors);
        CollectionAssert.AreEqual(new[] { "A", "C1", "C2" }, result.Entries.Select(e => e.id));
        Assert.AreEqual(DialogueLineType.Conversation, result.Entries[0].type);
        Assert.AreEqual(Speaker.Merchant, result.Entries[0].speaker);
        Assert.AreEqual("¡Está aquí!", result.Entries[0].textES);
        Assert.AreEqual("C1|C2", result.Entries[0].nextId);
    }

    [Test]
    public void Read_IgnoresExtraColumnsAndMissingTrailingCells()
    {
        CollectionAssert.IsEmpty(DialogueSheetReader.Read(
            "ID,Type,Speaker,Next_ID,EN,ES,Notes\nA,Bark,Merchant,,Hi,,todo\nB,Bark,Merchant,,Hi").Errors);
    }

    [TestCase(",Bark,Merchant,,Hi,", "ID")]
    [TestCase("A,Conv,Merchant,,Hi,", "Conv")]
    [TestCase("A,0,Merchant,,Hi,", "Type")]
    [TestCase("A,Bark,Nobody,,Hi,", "Nobody")]
    [TestCase("A,Bark,Merchant,, ,Hola", "EN")]
    [TestCase("A,Conversation,Merchant,GONE,Hi,", "GONE")]
    [TestCase("A,Conversation,Merchant,A|GONE,Hi,", "GONE")]
    [TestCase("A,Conversation,Merchant,A|,Hi,", "empty")]
    public void Read_BadRow_ReportsSheetRow(string row, string mentions)
    {
        // The multi-line cell and the blank row must not shift the reported row number.
        var result = DialogueSheetReader.Read(Header + "OK,Bark,Merchant,,\"Two\nlines\",\r\n,,,,,\r\n" + row);

        Assert.AreEqual(1, result.Errors.Count, string.Join("\n", result.Errors));
        StringAssert.StartsWith("Row 4:", result.Errors[0]);
        StringAssert.Contains(mentions, result.Errors[0]);
    }

    [Test]
    public void Read_RepeatedId_IsAnError()
    {
        var result = DialogueSheetReader.Read(Header + "A,Bark,Merchant,,Hi,\nA,Bark,Merchant,,Bye,");
        Assert.AreEqual(1, result.Errors.Count);
        StringAssert.StartsWith("Row 3:", result.Errors[0]);
    }

    [TestCase("")]
    [TestCase("ID,Type,Speaker,Next_ID,EN,ES\n,,,,,")]
    [TestCase("ID;Type;Speaker;Next_ID;EN;ES\nA;Bark;Merchant;;Hi;")]
    [TestCase("ID,Type,Speaker,EN,ES,Next_ID\nA,Bark,Merchant,Hi,Hola,")]
    [TestCase("ID,Type,Speaker,Next_ID,EN,ES\nA,Bark,Merchant,,\"Hi,")]
    public void Read_UnusableSheet_IsAnError(string csv)
    {
        CollectionAssert.IsNotEmpty(DialogueSheetReader.Read(csv).Errors);
    }

    [Test]
    public void Compare_ListsAddedChangedAndRemoved()
    {
        var before = DialogueSheetReader.Read(Header + "SAME,Bark,Merchant,,Hi,\nEDIT,Bark,Merchant,,Hi,\nGONE,Bark,Merchant,,Hi,").Entries;
        var after = DialogueSheetReader.Read(Header + "NEW,Bark,Merchant,,Hi,\nEDIT,Bark,Merchant,,Hi,Hola\nSAME,Bark,Merchant,,Hi,").Entries;

        var changes = DialogueSheetReader.Compare(before, after);

        CollectionAssert.AreEqual(new[] { "NEW" }, changes.Added);
        CollectionAssert.AreEqual(new[] { "EDIT" }, changes.Changed);
        CollectionAssert.AreEqual(new[] { "GONE" }, changes.Removed);
    }
}
