using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using NE.Standard.UI.Abstractions.Items;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.DataGrid;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.DataGrid;
using Xunit;

namespace NE.Test.Standard.UI.DataGrid;

/// <summary>
/// The server half of a cell's text. Against <c>Client/tests/datagrid-cell-corpus.json</c>, which the client's
/// <c>cell-format.test.ts</c> reads too, so a painted row and a row the client builds read the same; beside it, the values only
/// the server holds — a real that is no number (NaN, an infinity), which the page holds as the null the wire writes it as.
/// </summary>
public sealed class DataGridCellFormatterTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static TheoryData<string> CaseNames()
    {
        TheoryData<string> names = [];

        foreach (JsonNode? corpusCase in ReadCorpus()["cases"]!.AsArray())
            names.Add(corpusCase!["name"]!.GetValue<string>());

        return names;
    }

    private static JsonNode ReadCorpus()
        => JsonNode.Parse(File.ReadAllText(Path.Combine(RepositoryPaths.Root(), "src", "NE.Standard.UI.Web.DataGrid", "Client", "tests", "datagrid-cell-corpus.json")))!;

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void ACellReadsTheSameOnBothSides(string name)
    {
        JsonNode corpusCase = ReadCorpus()["cases"]!.AsArray().Single(entry => entry!["name"]!.GetValue<string>() == name)!;
        UIDataGridColumnKind kind = Enum.Parse<UIDataGridColumnKind>(corpusCase["kind"]!.GetValue<string>(), ignoreCase: true);
        List<UIChoice>? choices = corpusCase["choices"]?.AsObject().Select(static choice => new UIChoice(choice.Key, choice.Value!.GetValue<string>())).ToList();
        CultureInfo culture = corpusCase["culture"] is JsonNode cultureName ? CultureInfo.GetCultureInfo(cultureName.GetValue<string>()) : CultureInfo.InvariantCulture;
        var text = DataGridCellFormatter.Format(ClrValue(corpusCase), kind, corpusCase["format"]?.GetValue<string>(), corpusCase["currency"]?.GetValue<string>(), choices, culture, static words => words.Key);

        Assert.Equal(corpusCase["expected"]!.GetValue<string>(), text);
    }

    /// <summary>
    /// A value as the row's property would hold it: a JSON number as a double — or as the integer or decimal the case's <c>clr</c>
    /// names, read from its exact digits, which the page reads as a double — a text, a flag, or nothing.
    /// </summary>
    private static object? ClrValue(JsonNode corpusCase)
    {
        JsonNode? node = corpusCase["value"];

        return node?.GetValueKind() switch
        {
            JsonValueKind.Number when corpusCase["clr"]?.GetValue<string>() is "long" => node.GetValue<long>(),
            JsonValueKind.Number when corpusCase["clr"]?.GetValue<string>() is "decimal" => node.GetValue<decimal>(),
            JsonValueKind.Number => node.GetValue<double>(),
            JsonValueKind.String => node.GetValue<string>(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null
        };
    }

    [Fact]
    public void TheCorpusPacksAreTheInvariantCulture()
    {
        JsonNode corpus = ReadCorpus();

        Assert.True(JsonNode.DeepEquals(JsonSerializer.SerializeToNode(UINumberCulturePack.FromCulture(CultureInfo.InvariantCulture), JsonOptions), corpus["numberCulture"]));
        Assert.True(JsonNode.DeepEquals(JsonSerializer.SerializeToNode(UITemporalCulturePack.FromCulture(CultureInfo.InvariantCulture), JsonOptions), corpus["temporalCulture"]));

        foreach ((var name, JsonNode? packs) in corpus["cultures"]!.AsObject())
        {
            CultureInfo culture = CultureInfo.GetCultureInfo(name);

            Assert.True(JsonNode.DeepEquals(JsonSerializer.SerializeToNode(UINumberCulturePack.FromCulture(culture), JsonOptions), packs!["numberCulture"]), name);
            Assert.True(JsonNode.DeepEquals(JsonSerializer.SerializeToNode(UITemporalCulturePack.FromCulture(culture), JsonOptions), packs["temporalCulture"]), name);
        }
    }

    /// <summary>
    /// A file's formatter and the renderer write every corpus cell as one value formatted alone does, a money column's symbol by its own;
    /// a file a long or a decimal as a file formatted for it alone does, in the server's own digits, which the page's double may round.
    /// </summary>
    [Theory]
    [MemberData(nameof(CaseNames))]
    public void ACellFormattedOverSharedPacksReadsAsOneFormattedAlone(string name)
    {
        JsonNode corpusCase = ReadCorpus()["cases"]!.AsArray().Single(entry => entry!["name"]!.GetValue<string>() == name)!;
        UIDataGridColumnKind kind = Enum.Parse<UIDataGridColumnKind>(corpusCase["kind"]!.GetValue<string>(), ignoreCase: true);
        List<UIChoice>? choices = corpusCase["choices"]?.AsObject().Select(static choice => new UIChoice(choice.Key, choice.Value!.GetValue<string>())).ToList();
        CultureInfo culture = corpusCase["culture"] is JsonNode cultureName ? CultureInfo.GetCultureInfo(cultureName.GetValue<string>()) : CultureInfo.InvariantCulture;
        UIDataGridColumn column = new("value", "Value", UIGridUnit.Auto()) { Kind = kind, Format = corpusCase["format"]?.GetValue<string>(), Currency = corpusCase["currency"]?.GetValue<string>(), Choices = choices };
        UIDataGridColumn other = column with { Currency = "¤" };
        Func<object, UIDataGridColumn, string?> file = DataGridCellFormatter.AsCsvFormat(culture, static words => words.Key);
        var value = ClrValue(corpusCase);
        var alone = DataGridCellFormatter.Format(value, kind, column.Format, column.Currency, choices, culture, static words => words.Key);
        var otherAlone = DataGridCellFormatter.Format(value, kind, other.Format, other.Currency, choices, culture, static words => words.Key);

        // Twice over, the second time from packs the first one built; the two money symbols kept apart.
        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(alone, DataGridCellFormatter.Format(value, kind, column.Format, column.Currency, choices, DataGridCellRenderer.PacksOf(culture), static words => words.Key));

            // A file's writer asks for no cell holding nothing.
            if (value is null)
                continue;

            Assert.Equal(value is long or decimal ? FileAlone(value, column, culture) : alone, file(value, column));
            Assert.Equal(value is long or decimal ? FileAlone(value, other, culture) : otherAlone, file(value, other));
        }
    }

    private static string? FileAlone(object value, UIDataGridColumn column, CultureInfo culture)
        => DataGridCellFormatter.AsCsvFormat(culture, static words => words.Key)(value, column);

    /// <summary>A file of many cells formats each over its culture's packs, built once for the file rather than once per value.</summary>
    [Theory]
    [InlineData(UIDataGridColumnKind.Date, "dd MMMM yyyy", null)]
    [InlineData(UIDataGridColumnKind.Money, "C2", "€")]
    [InlineData(UIDataGridColumnKind.Number, "N2", null)]
    public void AFileFormatsItsCellsWithNoPacksOfTheirOwn(UIDataGridColumnKind kind, string format, string? currency)
    {
        CultureInfo culture = CultureInfo.GetCultureInfo("de-DE");
        UIDataGridColumn column = new("value", "Value", UIGridUnit.Auto()) { Kind = kind, Format = format, Currency = currency };
        object value = kind == UIDataGridColumnKind.Date ? new DateTime(2026, 9, 12) : -1823.25m;
        Func<object, UIDataGridColumn, string?> file = DataGridCellFormatter.AsCsvFormat(culture, null);
        UINumberCulturePack number = UINumberCulturePack.FromCulture(culture);
        UINumberCulturePack money = number with { CurrencySymbol = "€" };
        UITemporalCulturePack temporal = UITemporalCulturePack.FromCulture(culture);
        Func<string> bare = kind switch
        {
            UIDataGridColumnKind.Date => () => WebTemporalFormat.Format(new DateTime(2026, 9, 12), format, temporal),
            UIDataGridColumnKind.Money => () => WebNumberFormat.Format(-1823.25m, format, money),
            _ => () => WebNumberFormat.Format(-1823.25m, format, number)
        };

        Assert.Equal(bare(), file(value, column));

        var extra = AllocatedPerCall(() => file(value, column)) - AllocatedPerCall(bare);

        Assert.True(extra <= 32, $"A cell allocates {extra} bytes beyond its formatting.");
    }

    /// <summary>The bytes one call allocates, on average over many, after a warm-up that takes the first call's own.</summary>
    private static long AllocatedPerCall(Func<string?> call)
    {
        const int Calls = 1000;

        for (var i = 0; i < 100; i++)
            _ = call();

        var before = GC.GetAllocatedBytesForCurrentThread();

        for (var i = 0; i < Calls; i++)
            _ = call();

        return (GC.GetAllocatedBytesForCurrentThread() - before) / Calls;
    }

    [Fact]
    public void ACulturesPacksAreBuiltOnceForEveryCellPaintedInIt()
        => Assert.Same(DataGridCellRenderer.PacksOf(CultureInfo.GetCultureInfo("de-DE")), DataGridCellRenderer.PacksOf(CultureInfo.GetCultureInfo("de-DE")));

    [Fact]
    public void AColumnsChoicesAreWrittenOnceForEveryCellOfIt()
    {
        IReadOnlyList<UIChoice> choices = UIChoices.Boolean("Paid", "Open");
        var json = DataGridCellRenderer.ChoicesJson(choices);

        Assert.Equal(/*lang=json,strict*/ """{"true":"Paid","false":"Open"}""", json);
        Assert.Same(json, DataGridCellRenderer.ChoicesJson(choices));
    }

    /// <summary>A caption that is a key goes to the page as its phrase, arguments and all, and the server fills it from them too.</summary>
    [Fact]
    public void AKeyedChoiceCaptionTravelsAsItsPhraseAndIsFilledFromItsArguments()
    {
        IReadOnlyList<UIChoice> choices = [new("late", UIPhrase.Of("orders.late", ("days", 3))), new("open", "Open")];

        Assert.Equal(/*lang=json,strict*/ """{"late":{"key":"orders.late","args":{"days":3}},"open":"Open"}""", DataGridCellRenderer.ChoicesJson(choices));
        Assert.Equal("orders.late/3", DataGridCellFormatter.Format("late", UIDataGridColumnKind.Enum, null, null, choices, CultureInfo.InvariantCulture, static words => words.IsText ? words.Key : $"{words.Key}/{words.Arguments!["days"]}"));
    }

    /// <summary>
    /// A column and its cells keep a copy of the choices they were given: a caller's list growing after changes neither the cells' text
    /// nor the captions written beside it, which are written once for the list.
    /// </summary>
    [Fact]
    public void AColumnKeepsTheChoicesItWasGiven()
    {
        List<UIChoice> choices = [new("draft", "Draft")];
        UIDataGridColumn column = Assert.IsType<UIDataGridColumn>(Assert.Single(new DataGridComponent().AddEnumColumn("Status", "Status", choices).Columns));
        DataGridCellComponent cell = new DataGridCellComponent().SetChoices(choices);
        var json = DataGridCellRenderer.ChoicesJson(cell.Choices!);

        choices.Add(new UIChoice("shipped", "Shipped"));

        Assert.Equal("shipped", DataGridCellFormatter.Format("shipped", UIDataGridColumnKind.Enum, null, null, cell.Choices, CultureInfo.InvariantCulture, static words => words.Key));
        Assert.Equal(json, DataGridCellRenderer.ChoicesJson(cell.Choices!));
        Assert.Equal(["draft"], column.Choices!.Select(static choice => choice.Value));
    }

    /// <summary>
    /// A real JSON has no literal for travels as null, so its cell is painted as the corpus's empty one, in every kind: the page's
    /// first write would otherwise change it. It keeps no value for a footer or a language switch either.
    /// </summary>
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void ARealNoNumberHoldsIsAnEmptyCellAsTheNullItTravelsAs(double value)
    {
        foreach (UIDataGridColumnKind kind in Enum.GetValues<UIDataGridColumnKind>())
        {
            Assert.Equal(DataGridCellFormatter.Format(null, kind, "N2", null, null, CultureInfo.InvariantCulture, static words => words.Key), DataGridCellFormatter.Format(value, kind, "N2", null, null, CultureInfo.InvariantCulture, static words => words.Key));
            Assert.Equal(string.Empty, DataGridCellFormatter.Format((float)value, kind, "N2", null, null, CultureInfo.InvariantCulture, static words => words.Key));
            Assert.Null(DataGridCellFormatter.ChoiceValue(value, kind));
        }

        Assert.Null(DataGridCellFormatter.RawNumber(value));
    }
}
