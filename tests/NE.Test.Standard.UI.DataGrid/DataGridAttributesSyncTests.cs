using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NE.Standard.UI.DataGrid;
using NE.Standard.UI.Web.DataGrid;
using Xunit;

namespace NE.Test.Standard.UI.DataGrid;

/// <summary>
/// Holds the grid client's one name module, <c>data-grid-names.ts</c>, to what the server writes: the grid's attributes, classes,
/// events, words and cell operation to the renderers' constants, and every other client file to reading them from the module — or
/// the framework's from the plugin surface's <c>names</c> — rather than spelling one again.
/// </summary>
public sealed partial class DataGridAttributesSyncTests
{
    [Fact]
    public void EveryGridAttributeIsSpelledOnBothSides()
    {
        HashSet<string> server = Constants(typeof(DataGridComponentRenderer), typeof(DataGridCellRenderer))
            .Where(static value => value.StartsWith("data-ui-grid-", StringComparison.Ordinal))
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(server.Order(StringComparer.Ordinal), ReadTable("GridAttributes").Order(StringComparer.Ordinal));
    }

    [Fact]
    public void EveryGridClassTheClientReadsIsOneTheServerWrites()
        => AssertWrittenByServer("GridClasses", Constants(typeof(DataGridComponentRenderer), typeof(DataGridFilterRenderer)));

    [Fact]
    public void EveryEventIsSpelledOnBothSides()
        => Assert.Equal(Constants(typeof(DataGridEvents)).Order(StringComparer.Ordinal), ReadTable("GridEvents").Order(StringComparer.Ordinal));

    [Fact]
    public void EveryWordTheClientWritesIsAGridString()
        => AssertWrittenByServer("GridWords", Constants(typeof(DataGridStrings)));

    [Fact]
    public void TheCellOperationIsSpelledOnBothSides()
        => Assert.Equal(DataGridCellRenderer.ValueOperationKind, CellOperationKindRegex().Match(ReadNamesModule()).Groups["value"].Value);

    [Fact]
    public void NoControlOfTheGridsOwnTurnsOffNatively()
    {
        List<string> native = [];

        foreach (var path in Directory.EnumerateFiles(ClientSourceRoot(), "*.ts"))
        {
            foreach (Match match in NativeDisabledRegex().Matches(WithoutComments(File.ReadAllText(path))))
                native.Add($"{Path.GetFileName(path)}: {match.Value}");
        }

        foreach (var path in Directory.EnumerateFiles(WebSourceRoot(), "*.cs"))
        {
            foreach (Match match in NativeAttributeRegex().Matches(File.ReadAllText(path)))
                native.Add($"{Path.GetFileName(path)}: {match.Value}");
        }

        Assert.True(native.Count == 0, $"A native `disabled` drops the focus a control holds and a native `title` is a second tooltip; use `states.setDisabled` (a renderer: `WebClassNames.Disabled` with `aria-disabled`), and `data-ui-tooltip`: [{string.Join(", ", native)}].");
    }

    [Fact]
    public void NoOtherClientFileSpellsAName()
    {
        List<string> spelled = [];

        foreach (var path in Directory.EnumerateFiles(ClientSourceRoot(), "*.ts"))
        {
            if (Path.GetFileName(path) == "data-grid-names.ts")
                continue;

            foreach (Match match in NameLiteralRegex().Matches(WithoutComments(File.ReadAllText(path))))
                spelled.Add($"{Path.GetFileName(path)}: {match.Groups["name"].Value}");
        }

        Assert.True(spelled.Count == 0, $"These names are spelled beside their use rather than read from data-grid-names.ts or the plugin surface's `names`: [{string.Join(", ", spelled)}].");
    }

    private static void AssertWrittenByServer(string table, IEnumerable<string> server)
    {
        HashSet<string> written = server.ToHashSet(StringComparer.Ordinal);
        List<string> unknown = [.. ReadTable(table).Where(name => !written.Contains(name))];

        Assert.True(unknown.Count == 0, $"{table} in data-grid-names.ts names what no server constant writes: [{string.Join(", ", unknown)}].");
    }

    /// <summary>The string constants the types declare, public or not: a renderer keeps its class names protected.</summary>
    private static IEnumerable<string> Constants(params Type[] types)
        => types
            .SelectMany(static type => type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(static field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(static field => (string)field.GetRawConstantValue()!);

    /// <summary>The values of one of the module's tables, <c>export const Name = { key: "value", … } as const;</c>.</summary>
    private static List<string> ReadTable(string table)
    {
        Match block = Regex.Match(ReadNamesModule(), $@"export const {table} = \{{(?<body>[^}}]*)\}}");

        Assert.True(block.Success, $"data-grid-names.ts has no table {table}.");

        List<string> values = [.. EntryRegex().Matches(block.Groups["body"].Value).Select(static entry => entry.Groups["value"].Value)];

        Assert.NotEmpty(values);

        return values;
    }

    private static string ReadNamesModule()
        => File.ReadAllText(Path.Combine(ClientSourceRoot(), "data-grid-names.ts"));

    private static string WebSourceRoot()
        => Path.Combine(RepositoryPaths.Root(), "src", "NE.Standard.UI.Web.DataGrid");

    private static string ClientSourceRoot()
        => Path.Combine(WebSourceRoot(), "Client", "src");

    /// <summary>The source without its comment lines: a comment that names an attribute spells nothing the page reads.</summary>
    private static string WithoutComments(string source)
        => string.Join('\n', source.Split('\n').Where(static line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal) && !line.TrimStart().StartsWith('*', StringComparison.Ordinal) && !line.TrimStart().StartsWith("/**", StringComparison.Ordinal)));

    [GeneratedRegex("(?<key>[A-Za-z]+): \"(?<value>[^\"]+)\"")]
    private static partial Regex EntryRegex();

    [GeneratedRegex("export const CellOperationKind = \"(?<value>[^\"]+)\"")]
    private static partial Regex CellOperationKindRegex();

    // The property set, or the attribute by name — `setAttribute("disabled", …)`, `toggleAttribute('disabled', …)`.
    [GeneratedRegex("\\.disabled\\s*=(?!=)|[\"'`]disabled[\"'`]")]
    private static partial Regex NativeDisabledRegex();

    [GeneratedRegex("\"(?:disabled|title)\"")]
    private static partial Regex NativeAttributeRegex();

    // Inside quotes, a template, a selector's brackets or after a class selector's dot: an attribute or a class of the page.
    [GeneratedRegex("[\"'`\\[.](?<name>data-ui-[a-z0-9-]+|ui-[a-z0-9_-]+)")]
    private static partial Regex NameLiteralRegex();
}
