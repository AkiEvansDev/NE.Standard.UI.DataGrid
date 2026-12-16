using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NE.Standard.UI.Abstractions.Items;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.DataGrid;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Web.DataGrid;
using Xunit;

namespace NE.Test.Standard.UI.DataGrid;

/// <summary>
/// What the grid's CSV writer puts on the wire: the columns' captions, the rows' values, and the quoting RFC 4180 asks for.
/// </summary>
public sealed class UIDataGridCsvTests
{
    private sealed record Order(string Number, string Customer, decimal Total, System.DateTime Ordered, bool Paid, OrderStatus Status);

    private enum OrderStatus
    {
        Draft,
        Shipped
    }

    private static readonly IReadOnlyList<UITableColumn> Columns =
    [
        new UIDataGridColumn("detail", null, UIGridUnit.Absolute(40)) { DetailToggle = true },
        new UIDataGridColumn("Number", "Order", UIGridUnit.Auto()) { PropertyPath = "Number" },
        new UIDataGridColumn("Customer", "Customer", UIGridUnit.Auto()) { PropertyPath = "Customer" },
        new UIDataGridColumn("Total", "Total", UIGridUnit.Auto()) { Kind = UIDataGridColumnKind.Money, PropertyPath = "Total", Format = "C", Currency = "€" },
        new UIDataGridColumn("Ordered", "Ordered", UIGridUnit.Auto()) { Kind = UIDataGridColumnKind.Date, PropertyPath = "Ordered", Format = "dd MMM yyyy" },
        new UIDataGridColumn("Paid", "Paid", UIGridUnit.Auto()) { Kind = UIDataGridColumnKind.Boolean, PropertyPath = "Paid" },
        new UIDataGridColumn("Status", "Status", UIGridUnit.Auto()) { Kind = UIDataGridColumnKind.Enum, PropertyPath = "Status", Choices = UIChoices.FromEnum<OrderStatus>() }
    ];

    private static readonly IReadOnlyList<UITableColumn> NoteColumns = [new UIDataGridColumn("Note", "Note", UIGridUnit.Auto()) { PropertyPath = "Note" }];

    private static readonly Order[] Rows =
    [
        new("ORD-1", "Contoso", 1823.25m, new System.DateTime(2026, 9, 12, 10, 30, 0), true, OrderStatus.Shipped),
        new("ORD-2", "Tailspin, Inc.", 40m, new System.DateTime(2026, 1, 2, 0, 0, 0), false, OrderStatus.Draft)
    ];

    [Fact]
    public void TheHeaderIsTheCaptionsOfTheColumnsThatCarryAValue()
    {
        var csv = UIDataGridCsv.Write(Columns, Rows);

        Assert.StartsWith("Order,Customer,Total,Ordered,Paid,Status\r\n", csv, System.StringComparison.Ordinal);
    }

    [Fact]
    public void AContentCaptionIsWrittenAsItStands()
    {
        IReadOnlyList<UITableColumn> columns =
        [
            new UIDataGridColumn("Number", "Order", UIGridUnit.Auto()) { PropertyPath = "Number" },
            new UIDataGridColumn("Customer", "AP", UIGridUnit.Auto()) { PropertyPath = "Customer", IsContent = true }
        ];

        var csv = UIDataGridCsv.Write(columns, Rows, new UIDataGridCsvOptions { Translate = static caption => caption.Key.ToUpperInvariant() });

        Assert.StartsWith("ORDER,AP\r\n", csv, System.StringComparison.Ordinal);
    }

    [Fact]
    public void AsContentAndContentCaptionsOptionKeepEveryColumnCaptionUntranslated()
    {
        DataGridComponent grid = new DataGridComponent()
            .AsContent(DataGridComponent.ColumnsProperty)
            .AddTextColumn("Order", "Number")
            .AddTextColumn("Customer", "Customer");

        var fromGrid = UIDataGridCsv.Write(grid.Columns, Rows, new UIDataGridCsvOptions { Translate = static caption => caption.Key.ToUpperInvariant() });
        var fromOption = UIDataGridCsv.Write(Columns, Rows, new UIDataGridCsvOptions { ContentCaptions = true, Translate = static caption => caption.Key.ToUpperInvariant() });

        Assert.StartsWith("Order,Customer\r\n", fromGrid, System.StringComparison.Ordinal);
        Assert.StartsWith("Order,Customer,Total,Ordered,Paid,Status\r\n", fromOption, System.StringComparison.Ordinal);
    }

    /// <summary>A caption that is a key reaches the translator as its phrase; with none, the key itself is written.</summary>
    [Fact]
    public void AKeyedCaptionIsTranslatedWithItsArguments()
    {
        IReadOnlyList<UITableColumn> columns = [new UIDataGridColumn("Number", UIPhrase.Of("orders.number", ("unit", "#")), UIGridUnit.Auto()) { PropertyPath = "Number" }];

        var translated = UIDataGridCsv.Write(columns, Rows, new UIDataGridCsvOptions { Translate = static caption => $"{caption.Key} {caption.Arguments!["unit"]}" });
        var plain = UIDataGridCsv.Write(columns, Rows);

        Assert.StartsWith("orders.number #\r\n", translated, System.StringComparison.Ordinal);
        Assert.StartsWith("orders.number\r\n", plain, System.StringComparison.Ordinal);
    }

    [Fact]
    public void ValuesAreWrittenForAReaderThatParsesThem()
    {
        var csv = UIDataGridCsv.Write(Columns, Rows);

        Assert.Contains("ORD-1,Contoso,1823.25,2026-09-12T10:30:00,true,Shipped\r\n", csv, System.StringComparison.Ordinal);
    }

    [Fact]
    public void AFieldHoldingTheSeparatorIsQuoted()
    {
        var csv = UIDataGridCsv.Write(Columns, Rows);

        Assert.Contains("\"Tailspin, Inc.\"", csv, System.StringComparison.Ordinal);
    }

    [Fact]
    public void QuotesInsideAFieldAreDoubled()
    {
        Order[] rows = [new("ORD-3", "The \"Big\" Company", 1m, new System.DateTime(2026, 1, 1), false, OrderStatus.Draft)];

        var csv = UIDataGridCsv.Write(Columns, rows);

        Assert.Contains("\"The \"\"Big\"\" Company\"", csv, System.StringComparison.Ordinal);
    }

    [Fact]
    public void FormattedWritesWhatTheCellsShow()
    {
        var csv = UIDataGridCsv.Write(Columns, Rows, new UIDataGridCsvOptions { Format = DataGridCellFormatter.AsCsvFormat(CultureInfo.GetCultureInfo("en-GB"), null) });

        Assert.Contains("\"€1,823.25\"", csv, System.StringComparison.Ordinal);
        Assert.Contains(" 2026,", csv, System.StringComparison.Ordinal);
        Assert.Contains(",true,", csv, System.StringComparison.Ordinal);
    }

    [Fact]
    public void AnotherSeparatorIsWrittenAndQuotedAgainst()
    {
        var csv = UIDataGridCsv.Write(Columns, Rows, new UIDataGridCsvOptions { Separator = ';' });

        Assert.StartsWith("Order;Customer;Total;Ordered;Paid;Status\r\n", csv, System.StringComparison.Ordinal);
        Assert.Contains(";Tailspin, Inc.;", csv, System.StringComparison.Ordinal);
    }

    [Fact]
    public void TheBytesCarryAByteOrderMarkSoASpreadsheetReadsThemAsUtf8()
    {
        var bytes = UIDataGridCsv.WriteBytes(Columns, Rows);

        Assert.Equal(0xEF, bytes[0]);
        Assert.Equal(0xBB, bytes[1]);
        Assert.Equal(0xBF, bytes[2]);
    }

    /// <summary>Written straight into bytes, the file is the text's own: a byte-order mark, then the text as UTF-8, a character past one unit too.</summary>
    [Fact]
    public void TheBytesAreTheTextBehindItsByteOrderMark()
    {
        Order[] rows = [.. Rows, new("ORD-5", "Ünal, 東京 \U0001F600", 7.5m, new System.DateTime(2026, 3, 4), true, OrderStatus.Shipped)];
        UIDataGridCsvOptions options = new() { Format = DataGridCellFormatter.AsCsvFormat(CultureInfo.GetCultureInfo("de-DE"), null), Separator = ';' };

        byte[] expected = [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(UIDataGridCsv.Write(Columns, rows, options))];

        Assert.Equal(expected, UIDataGridCsv.WriteBytes(Columns, rows, options));
    }

    [Fact]
    public void TextASpreadsheetWouldRunAsAFormulaIsWrittenBehindAQuote()
    {
        Order[] rows =
        [
            new("=HYPERLINK(\"http://evil/\")", "+cmd", 1m, new System.DateTime(2026, 1, 1), false, OrderStatus.Draft),
            new("@SUM(A1)", "-2+3", -5m, new System.DateTime(2026, 1, 1), false, OrderStatus.Draft)
        ];

        var csv = UIDataGridCsv.Write(Columns, rows);

        Assert.Contains("\"'=HYPERLINK(\"\"http://evil/\"\")\",'+cmd,1,", csv, System.StringComparison.Ordinal);
        Assert.Contains("'@SUM(A1),'-2+3,-5,", csv, System.StringComparison.Ordinal);
    }

    /// <summary>A flag's or a choice's caption is words — the author's or a row's — however typed the value behind it.</summary>
    [Fact]
    public void ACaptionTheCellsShowIsJudgedAsWords()
    {
        IReadOnlyList<UITableColumn> columns =
        [
            new UIDataGridColumn("Status", "Status", UIGridUnit.Auto()) { Kind = UIDataGridColumnKind.Enum, PropertyPath = "Status", Choices = [new UIChoice("Draft", "=HYPERLINK(\"http://evil/\")"), new UIChoice("Shipped", "Shipped")] },
            new UIDataGridColumn("Paid", "Paid", UIGridUnit.Auto()) { Kind = UIDataGridColumnKind.Boolean, PropertyPath = "Paid", Choices = UIChoices.Boolean("@paid", "-unpaid") }
        ];

        var csv = UIDataGridCsv.Write(columns, Rows, new UIDataGridCsvOptions { Format = DataGridCellFormatter.AsCsvFormat(CultureInfo.InvariantCulture, null) });

        Assert.Equal("Status,Paid\r\nShipped,'@paid\r\n\"'=HYPERLINK(\"\"http://evil/\"\")\",'-unpaid\r\n", csv);
    }

    /// <summary>A comma's file opened where the list separator is a semicolon splits at the semicolon, and the formula after it starts a cell.</summary>
    [Fact]
    public void AFormulaAfterASemicolonInACommasFileIsWrittenBehindAQuote()
    {
        Reading[] rows = [new("1", "x;=cmd|' /C calc'!A0;y")];

        var csv = UIDataGridCsv.Write(NoteColumns, rows);

        Assert.Equal("Note\r\nx;'=cmd|' /C calc'!A0;y\r\n", csv);
    }

    /// <summary>A semicolon's file opened where the list separator is a comma splits at the comma; a tab splits a pasted line too.</summary>
    [Fact]
    public void AFormulaAfterACommaOrATabInASemicolonsFileIsWrittenBehindAQuote()
    {
        Reading[] rows = [new("1", "a,+1\t@SUM(A1)")];

        var csv = UIDataGridCsv.Write(NoteColumns, rows, new UIDataGridCsvOptions { Separator = ';' });

        Assert.Equal("Note\r\na,'+1\t'@SUM(A1)\r\n", csv);
    }

    /// <summary>One rule whatever the separator, the file's own among them where quoting already keeps the field whole; a caption is a field too.</summary>
    [Fact]
    public void AFormulaAfterTheFilesOwnSeparatorIsWrittenBehindAQuoteInAQuotedField()
    {
        IReadOnlyList<UITableColumn> columns = [new UIDataGridColumn("Note", "Note;=1+1", UIGridUnit.Auto()) { PropertyPath = "Note" }];
        Reading[] rows = [new("1", "a,-2,b")];

        var csv = UIDataGridCsv.Write(columns, rows);

        Assert.Equal("Note;'=1+1\r\n\"a,'-2,b\"\r\n", csv);
    }

    /// <summary>A choice's caption over a number is words, however numeric the value it stands for.</summary>
    [Fact]
    public void AChoicesCaptionOverANumberIsDisarmed()
    {
        IReadOnlyList<UITableColumn> columns = [RankColumn([new UIChoice("1", "-1+1")])];
        Rank[] rows = [new(1)];

        var csv = UIDataGridCsv.Write(columns, rows, new UIDataGridCsvOptions { Format = DataGridCellFormatter.AsCsvFormat(CultureInfo.InvariantCulture, null) });

        Assert.Equal("Level\r\n'-1+1\r\n", csv);
    }

    /// <summary>A choice that matched none writes the value's own number, whose minus is a sign as any number's is.</summary>
    [Fact]
    public void AChoiceThatMatchedNoneKeepsItsNumbersMinus()
    {
        IReadOnlyList<UITableColumn> columns = [RankColumn([new UIChoice("1", "One")])];
        Rank[] rows = [new(-1)];

        var csv = UIDataGridCsv.Write(columns, rows, new UIDataGridCsvOptions { Format = DataGridCellFormatter.AsCsvFormat(CultureInfo.InvariantCulture, null) });

        Assert.Equal("Level\r\n-1\r\n", csv);
    }

    /// <summary>An enum value with no name of its own is written as its number, plainly or as the cells show it.</summary>
    [Fact]
    public void AnEnumValueWithNoNameKeepsItsNumbersMinus()
    {
        Order[] rows = [new("ORD-6", "Contoso", 1m, new System.DateTime(2026, 1, 1), false, (OrderStatus)(-1))];

        var plain = UIDataGridCsv.Write(Columns, rows);
        var formatted = UIDataGridCsv.Write(Columns, rows, new UIDataGridCsvOptions { Format = DataGridCellFormatter.AsCsvFormat(CultureInfo.InvariantCulture, null) });

        Assert.EndsWith(",false,-1\r\n", plain, System.StringComparison.Ordinal);
        Assert.EndsWith(",false,-1\r\n", formatted, System.StringComparison.Ordinal);
    }

    /// <summary>
    /// A NaN or an infinity is no number to a spreadsheet — read as a formula, <c>-Infinity</c> names nothing — and the grid shows the
    /// null it travels as: its cell is empty, plainly or as the cells show it.
    /// </summary>
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void ANaNOrAnInfinityIsWrittenEmptyAsTheGridShowsIt(double value)
    {
        IReadOnlyList<UITableColumn> columns = [new UIDataGridColumn("Value", "Value", UIGridUnit.Auto()) { PropertyPath = "Value" }];
        Real[] rows = [new(value)];

        var plain = UIDataGridCsv.Write(columns, rows);
        var formatted = UIDataGridCsv.Write(columns, rows, new UIDataGridCsvOptions { Format = DataGridCellFormatter.AsCsvFormat(CultureInfo.InvariantCulture, null) });

        Assert.Equal("Value\r\n\r\n", plain);
        Assert.Equal("Value\r\n\r\n", formatted);
    }

    /// <summary>
    /// A file written as the grid shows its cells keeps the server's own digits, which the page's double rounds past fifteen: an id
    /// past 2^53 is the row's id, a long decimal its own amount — under a format, in a text column and as a choice alike.
    /// </summary>
    [Fact]
    public void AFileKeepsTheServersDigitsWhereThePageRoundsThem()
    {
        IReadOnlyList<UITableColumn> columns =
        [
            new UIDataGridColumn("Id", "Id", UIGridUnit.Auto()) { Kind = UIDataGridColumnKind.Number, PropertyPath = "Id" },
            new UIDataGridColumn("Grouped", "Grouped", UIGridUnit.Auto()) { Kind = UIDataGridColumnKind.Number, PropertyPath = "Id", Format = "N0" },
            new UIDataGridColumn("Text", "Text", UIGridUnit.Auto()) { PropertyPath = "Id" },
            new UIDataGridColumn("Choice", "Choice", UIGridUnit.Auto()) { Kind = UIDataGridColumnKind.Enum, PropertyPath = "Amount" },
            new UIDataGridColumn("Amount", "Amount", UIGridUnit.Auto()) { Kind = UIDataGridColumnKind.Money, PropertyPath = "Amount", Format = "N10" }
        ];
        Ledger[] rows = [new(9007199254740993, -1522867936.0464371247640621m)];

        var csv = UIDataGridCsv.Write(columns, rows, new UIDataGridCsvOptions { Format = DataGridCellFormatter.AsCsvFormat(CultureInfo.InvariantCulture, null), Separator = ';' });

        Assert.Equal("Id;Grouped;Text;Choice;Amount\r\n9007199254740993;9,007,199,254,740,993;9007199254740993;-1522867936.0464371247640621;-1,522,867,936.0464371248\r\n", csv);
    }

    [Fact]
    public void AHeaderASpreadsheetWouldRunIsWrittenBehindAQuote()
    {
        IReadOnlyList<UITableColumn> columns =
        [
            new UIDataGridColumn("Number", "=SUM(A1)", UIGridUnit.Auto()) { PropertyPath = "Number" },
            new UIDataGridColumn("Customer", "-Customer", UIGridUnit.Auto()) { PropertyPath = "Customer", IsContent = true }
        ];

        var csv = UIDataGridCsv.Write(columns, Rows);

        Assert.StartsWith("'=SUM(A1),'-Customer\r\n", csv, System.StringComparison.Ordinal);
    }

    [Fact]
    public void AFormattedNegativeNumberKeepsItsMinus()
    {
        Order[] rows = [new("ORD-4", "Contoso", -12.5m, new System.DateTime(2026, 1, 1), false, OrderStatus.Draft)];

        var csv = UIDataGridCsv.Write(Columns, rows, new UIDataGridCsvOptions { Format = DataGridCellFormatter.AsCsvFormat(CultureInfo.GetCultureInfo("en-GB"), null) });

        Assert.DoesNotContain("'-", csv, System.StringComparison.Ordinal);
        Assert.DoesNotContain("'€", csv, System.StringComparison.Ordinal);
    }

    [Fact]
    public void EscapingFormulasCanBeTurnedOff()
    {
        Order[] rows = [new("=1+1", "Contoso", 1m, new System.DateTime(2026, 1, 1), false, OrderStatus.Draft)];

        var csv = UIDataGridCsv.Write(Columns, rows, new UIDataGridCsvOptions { EscapeFormulas = false });

        Assert.Contains("\r\n=1+1,Contoso,", csv, System.StringComparison.Ordinal);
    }

    [Fact]
    public void ATablesOwnColumnReadsNoPropertyAndIsLeftOut()
    {
        IReadOnlyList<UITableColumn> columns = [new UITableColumn("5", "Actions", UIGridUnit.Auto()), .. Columns];

        var csv = UIDataGridCsv.Write(columns, Rows);

        Assert.StartsWith("Order,Customer,", csv, System.StringComparison.Ordinal);
    }

    [Fact]
    public void AMomentWithAnOffsetIsWrittenAsItsUtcMomentInTheShapeOfOneWithout()
    {
        IReadOnlyList<UITableColumn> columns = [new UIDataGridColumn("At", "At", UIGridUnit.Auto()) { Kind = UIDataGridColumnKind.Date, PropertyPath = "At" }];
        Stamp[] rows = [new(new System.DateTimeOffset(2026, 9, 12, 12, 30, 15, 250, System.TimeSpan.FromHours(2)))];

        var csv = UIDataGridCsv.Write(columns, rows);

        Assert.Equal("At\r\n2026-09-12T10:30:15\r\n", csv);
    }

    [Fact]
    public void ABooleanWhoseOtherWordIsTheGridsKeyWritesItsValueWithoutATranslator()
    {
        IReadOnlyList<UITableColumn> columns = [new UIDataGridColumn("Paid", "Paid", UIGridUnit.Auto()) { Kind = UIDataGridColumnKind.Boolean, PropertyPath = "Paid", Choices = UIChoices.Boolean("Paid", DataGridStrings.No) }];
        Flag[] rows = [new(true), new(false)];

        var csv = UIDataGridCsv.Write(columns, rows, new UIDataGridCsvOptions { Format = DataGridCellFormatter.AsCsvFormat(CultureInfo.InvariantCulture, null) });

        Assert.Equal("Paid\r\nPaid\r\nfalse\r\n", csv);
    }

    [Fact]
    public void ANumberColumnsNumericTextKeepsItsMinusWhereATextColumnsIsDisarmed()
    {
        IReadOnlyList<UITableColumn> columns =
        [
            new UIDataGridColumn("Amount", "Amount", UIGridUnit.Auto()) { Kind = UIDataGridColumnKind.Number, PropertyPath = "Amount" },
            new UIDataGridColumn("Note", "Note", UIGridUnit.Auto()) { PropertyPath = "Note" }
        ];
        Reading[] rows = [new("-5", "-5")];

        var csv = UIDataGridCsv.Write(columns, rows);

        Assert.Equal("Amount,Note\r\n-5,'-5\r\n", csv);
    }

    /// <summary>A file written as the grid shows its cells writes a real in a text column as the page does, in any culture.</summary>
    [Fact]
    public void ARealInATextColumnIsWrittenAsTheGridShowsIt()
    {
        IReadOnlyList<UITableColumn> columns = [new UIDataGridColumn("Value", "Value", UIGridUnit.Auto()) { PropertyPath = "Value" }];
        Real[] rows = [new(1e21), new(1e15), new(-1.5e-7), new(12.5)];

        var csv = UIDataGridCsv.Write(columns, rows, new UIDataGridCsvOptions { Format = DataGridCellFormatter.AsCsvFormat(CultureInfo.GetCultureInfo("ru-RU"), null) });

        Assert.Equal("Value\r\n1e+21\r\n1000000000000000\r\n-1.5e-7\r\n12.5\r\n", csv);
    }

    [Fact]
    public void ANestedPathIsReadAStepAtATime()
    {
        IReadOnlyList<UITableColumn> columns = [new UIDataGridColumn("City", "City", UIGridUnit.Auto()) { PropertyPath = "Address.City" }];
        Shipment[] rows = [new(new Address("Riga"), 1m), new(null, 2m)];

        var csv = UIDataGridCsv.Write(columns, rows);

        Assert.Equal("City\r\nRiga\r\n\r\n", csv);
    }

    [Fact]
    public void AColumnWithNoCaptionIsHeadedAsTheGridNamesIt()
    {
        IReadOnlyList<UITableColumn> columns =
        [
            new UIDataGridColumn("Address.City", null, UIGridUnit.Auto()) { PropertyPath = "Address.City" },
            new UIDataGridColumn("total", null, UIGridUnit.Auto()) { SortPath = "TotalAmount" }
        ];
        Shipment[] rows = [new(new Address("Riga"), 1m)];

        var csv = UIDataGridCsv.Write(columns, rows, new UIDataGridCsvOptions { Translate = static caption => $"[{caption.Key}]" });

        Assert.StartsWith("[City],[Total amount]\r\n", csv, System.StringComparison.Ordinal);
    }

    [Fact]
    public void AColumnExportsTheRawValueItSortsBy()
    {
        IReadOnlyList<UITableColumn> columns = [new UIDataGridColumn("Total", "Total", UIGridUnit.Auto()) { PropertyPath = "TotalText", SortPath = "TotalAmount" }];
        Shipment[] rows = [new(null, 12.5m)];

        var csv = UIDataGridCsv.Write(columns, rows);

        Assert.Equal("Total\r\n12.5\r\n", csv);
    }

    [Fact]
    public void ACustomFormatterReturningMinusFormulasIsDisarmedWhileFormattedNegativeCurrencyKeepsItsMinus()
    {
        IReadOnlyList<UITableColumn> columns = [new UIDataGridColumn("Value", "Value", UIGridUnit.Auto()) { Kind = UIDataGridColumnKind.Number, PropertyPath = "Value" }];
        Real[] rows = [new(-12.5), new(-2), new(-4)];
        UIDataGridCsvOptions options = new()
        {
            Format = static (raw, _) => raw switch
            {
                -12.5 => "-€12.50",
                -2d => "-2+2",
                _ => "-4;=CMD()"
            }
        };

        var csv = UIDataGridCsv.Write(columns, rows, options);

        Assert.Equal("Value\r\n-€12.50\r\n'-2+2\r\n'-4;'=CMD()\r\n", csv);
    }

    [Fact]
    public async System.Threading.Tasks.Task WriteAsyncStreamsExactUtf8BytesWithBomAndTypedColumns()
    {
        IReadOnlyList<UITableColumn> columns =
        [
            .. Columns,
            new UIDataGridColumn("City", "City", UIGridUnit.Auto()) { PropertyPath = "Address.City" },
            new UIDataGridColumn("Delta", "Delta", UIGridUnit.Auto()) { Kind = UIDataGridColumnKind.Number, PropertyPath = "Delta" }
        ];

        ShipmentRow[] rows =
        [
            new("ORD-1", "Contoso", -1823.25m, new System.DateTime(2026, 9, 12, 10, 30, 0), true, OrderStatus.Shipped, new Address("Tallinn"), -0.0),
            new("ORD-2", "Tailspin, \"Inc.\"", 40m, new System.DateTime(2026, 1, 2, 0, 0, 0), false, OrderStatus.Draft, null, double.NaN)
        ];

        var expected = UIDataGridCsv.WriteBytes(columns, rows);
        using System.IO.MemoryStream streamed = new();
        await UIDataGridCsv.WriteAsync(streamed, columns, rows, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(expected, streamed.ToArray());
        var text = Encoding.UTF8.GetString(streamed.ToArray());
        Assert.Contains("-1823.25", text, System.StringComparison.Ordinal);
        Assert.Contains(",Tallinn,-0\r\n", text, System.StringComparison.Ordinal);
        Assert.Contains(",,", text, System.StringComparison.Ordinal);
    }

    [Fact]
    public async System.Threading.Tasks.Task WriteAsyncStreamsLargeExportsWithoutSynchronousWrites()
    {
        ShipmentRow[] rows = new ShipmentRow[800];

        for (var i = 0; i < rows.Length; i++)
            rows[i] = new($"ORD-{i:D4}", $"Customer-{i:D4} Logistics Group", 1234.50m + i, new System.DateTime(2026, 9, 12, 10, 30, 0), (i & 1) == 0, OrderStatus.Shipped, new Address("Tallinn"), i * 0.25);

        var expected = UIDataGridCsv.WriteBytes(Columns, rows);
        Assert.True(expected.Length > 32 * 1024);

        using AsyncOnlyMemoryStream destination = new();
        await UIDataGridCsv.WriteAsync(destination, Columns, rows, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(expected, destination.ToArray());
    }

    [Fact]
    public void WriteReadsHiddenNewPropertiesCaseDifferingPropertiesAndExpandoObjects()
    {
        IReadOnlyList<UITableColumn> hiddenColumns = [new UIDataGridColumn("Title", "Title", UIGridUnit.Auto()) { PropertyPath = "Title" }];
        DerivedHiddenRow[] hiddenRows = [new()];

        Assert.Equal("Title\r\nderived\r\n", UIDataGridCsv.Write(hiddenColumns, hiddenRows));

        IReadOnlyList<UITableColumn> caseColumns = [new UIDataGridColumn("Code", "Code", UIGridUnit.Auto()) { PropertyPath = "Code" }];
        CaseCollisionRow[] caseRows = [new("UPPER", "lower")];

        Assert.Equal("Code\r\nUPPER\r\n", UIDataGridCsv.Write(caseColumns, caseRows));

        System.Dynamic.ExpandoObject dynamicRow = new();
        IDictionary<string, object?> dynamicFields = dynamicRow;
        dynamicFields["Code"] = "DYN-8";

        System.Dynamic.ExpandoObject[] dynamicRows = [dynamicRow];

        Assert.Equal("Code\r\nDYN-8\r\n", UIDataGridCsv.Write(caseColumns, dynamicRows));
    }

    [Fact]
    public async System.Threading.Tasks.Task WriteAsyncPreservesSurrogatePairsAcrossStringBuilderChunkBoundaries()
    {
        // Header "Note\r\n" is 6 chars; a prefix of 16377 'a' chars puts the high surrogate of 😀 at index 16383 and the low
        // surrogate at index 16384 — right across StringBuilder's initial 16384-char chunk boundary.
        var note = string.Concat(new string('a', 16377), "\U0001F600", "tail");
        Reading[] rows = [new("1", note)];

        var expected = UIDataGridCsv.WriteBytes(NoteColumns, rows);
        using AsyncOnlyMemoryStream destination = new();
        await UIDataGridCsv.WriteAsync(destination, NoteColumns, rows, cancellationToken: TestContext.Current.CancellationToken);

        var actual = destination.ToArray();
        Assert.Equal(expected, actual);
        Assert.DoesNotContain("\uFFFD", Encoding.UTF8.GetString(actual), System.StringComparison.Ordinal);
    }

    [Fact]
    public async System.Threading.Tasks.Task WriteAndWriteAsyncFallBackToDictionaryLookupForDictionarySegments()
    {
        IReadOnlyList<UITableColumn> columns =
        [
            new UIDataGridColumn("Code", "Code", UIGridUnit.Auto()) { PropertyPath = "Bag.Code" },
            new UIDataGridColumn("Count", "Count", UIGridUnit.Auto()) { Kind = UIDataGridColumnKind.Number, PropertyPath = "Bag.Count" },
            new UIDataGridColumn("Tag", "Tag", UIGridUnit.Auto()) { PropertyPath = "ReadOnlyBag.Tag" }
        ];

        Dictionary<string, object?> bag = new()
        {
            ["Code"] = "BAG-2",
            ["Count"] = 42
        };
        IReadOnlyDictionary<string, object?> readOnlyBag = new Dictionary<string, object?>
        {
            ["Tag"] = "vip"
        };
        BagRow[] rows = [new(bag, readOnlyBag), new(null, null)];

        var csv = UIDataGridCsv.Write(columns, rows);
        Assert.Equal("Code,Count,Tag\r\nBAG-2,42,vip\r\n,,\r\n", csv);

        using System.IO.MemoryStream streamed = new();
        await UIDataGridCsv.WriteAsync(streamed, columns, rows, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(UIDataGridCsv.WriteBytes(columns, rows), streamed.ToArray());
    }

    private sealed record BagRow(Dictionary<string, object?>? Bag, IReadOnlyDictionary<string, object?>? ReadOnlyBag);

    private sealed record ShipmentRow(string Number, string Customer, decimal Total, System.DateTime Ordered, bool Paid, OrderStatus Status, Address? Address, double Delta);

    private sealed record Address(string City);

    private sealed record Shipment(Address? Address, decimal TotalAmount)
    {
        public string TotalText => string.Create(CultureInfo.InvariantCulture, $"€{TotalAmount}");
    }

    private sealed record Stamp(System.DateTimeOffset At);

    private sealed record Real(double Value);

    private sealed record Ledger(long Id, decimal Amount);

    private sealed record Flag(bool Paid);

    private sealed record Reading(string Amount, string Note);

    private sealed record Rank(int Level);

    /// <summary>An enum column over a number, captioned by the given choices.</summary>
    private static UIDataGridColumn RankColumn(IReadOnlyList<UIChoice> choices)
        => new("Level", "Level", UIGridUnit.Auto()) { Kind = UIDataGridColumnKind.Enum, PropertyPath = "Level", Choices = choices };

    private class BaseRow
    {
        public string Title => "base";
    }

    private sealed class DerivedHiddenRow : BaseRow
    {
        public new string Title => "derived";
    }

    private sealed record CaseCollisionRow(string Code, string code);

    private sealed class AsyncOnlyMemoryStream : System.IO.Stream
    {
        private readonly System.IO.MemoryStream _inner = new();

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => _inner.Length;

        public override long Position
        {
            get => _inner.Position;
            set => throw new System.NotSupportedException();
        }

        public byte[] ToArray()
            => _inner.ToArray();

        public override void Flush()
            => throw new System.InvalidOperationException("Synchronous Flush is disallowed.");

        public override System.Threading.Tasks.Task FlushAsync(System.Threading.CancellationToken cancellationToken)
            => _inner.FlushAsync(cancellationToken);

        public override int Read(byte[] buffer, int offset, int count)
            => throw new System.NotSupportedException();

        public override long Seek(long offset, System.IO.SeekOrigin origin)
            => throw new System.NotSupportedException();

        public override void SetLength(long value)
            => throw new System.NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count)
            => throw new System.InvalidOperationException("Synchronous Write is disallowed.");

        public override void Write(System.ReadOnlySpan<byte> buffer)
            => throw new System.InvalidOperationException("Synchronous Write is disallowed.");

        public override System.Threading.Tasks.Task WriteAsync(byte[] buffer, int offset, int count, System.Threading.CancellationToken cancellationToken)
            => _inner.WriteAsync(buffer, offset, count, cancellationToken);

        public override System.Threading.Tasks.ValueTask WriteAsync(System.ReadOnlyMemory<byte> buffer, System.Threading.CancellationToken cancellationToken = default)
            => _inner.WriteAsync(buffer, cancellationToken);

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _inner.Dispose();

            base.Dispose(disposing);
        }
    }
}
