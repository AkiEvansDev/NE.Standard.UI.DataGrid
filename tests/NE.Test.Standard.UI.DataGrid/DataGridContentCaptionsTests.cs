using System;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NE.Standard.UI.Abstractions.Items;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.DataGrid;
using NE.Standard.UI.Shell.Localization;
using Xunit;

namespace NE.Test.Standard.UI.DataGrid;

/// <summary>
/// A column's caption is judged once, at the column, however many of the grid's parts name it again (the chooser, a filter); and a
/// caption marked content — by its column or by <c>AsContent</c> on the grid's columns — is content in every one of them.
/// </summary>
public sealed class DataGridContentCaptionsTests
{
    [Fact]
    public void ACaptionIsJudgedAtItsColumnAndNotAgainByTheChooserOrAFilter()
    {
        using RecordingLoggerProvider log = new();
        UIApplication application = Build<CaptionsView>(log);

        Assert.Equal(["Cost"], Unkeyed(application));

        var line = Assert.Single(log.Log.Lines, static line => line.Contains("Cost", StringComparison.Ordinal));

        Assert.Contains("datagrid.grid 'cards', Columns 'Cost'", line, StringComparison.Ordinal);
    }

    [Fact]
    public void AContentColumnIsContentInTheChooserAndInItsFilter()
    {
        DataGridComponent grid = new CaptionsView().Grid;
        MenuItem[] entries = [.. Assert.IsType<MenuComponent>(grid.Regions[DataGridComponent.ColumnsRegionName]).Items!.Cast<MenuItem>()];

        Assert.Equal([false, true, false], entries.Select(static entry => entry.IsContent));
        Assert.False(Filter(grid, "Cost").IsContent(DataGridFilterComponent.TitleProperty));
        Assert.True(Filter(grid, "Ap").IsContent(DataGridFilterComponent.TitleProperty));
    }

    /// <summary>Said after the chooser and the filters were built, as before: the grid's parts follow its columns either way.</summary>
    [Fact]
    public void ContentColumnsReachTheChooserAndTheFiltersBuiltBeforeThem()
    {
        DataGridComponent grid = new DataGridComponent()
            .SetColumnChooser()
            .AddTextColumn("Cost", "Cost", sortable: true, filterable: true)
            .AddDetailColumn()
            .AsContent(DataGridComponent.ColumnsProperty);

        MenuItem[] entries = [.. Assert.IsType<MenuComponent>(grid.Regions[DataGridComponent.ColumnsRegionName]).Items!.Cast<MenuItem>()];

        // The detail column's entry is the grid's own word, which stays a key.
        Assert.Equal([true, false], entries.Select(static entry => entry.IsContent));
        Assert.True(Filter(grid, "Cost").IsContent(DataGridFilterComponent.TitleProperty));
        using RecordingLoggerProvider log = new();

        Assert.Empty(Unkeyed(Build<ContentColumnsView>(log)));
    }

    [Fact]
    public void EveryAddingVerbTakesAContentCaption()
    {
        DataGridComponent grid = new DataGridComponent()
            .AddTextColumn("Name", "Name", content: true)
            .AddNumberColumn("AP", "Ap", content: true)
            .AddMoneyColumn("Total", "Total")
            .AddDateColumn("Due", "Due", content: true)
            .AddBooleanColumn("Paid", "Paid", content: true)
            .AddEnumColumn("Kind", "Kind", [new UIChoice("a", "A")], content: true)
            .AddColumn("Cell", new DataGridCellComponent(), "Cell", content: true)
            .AddEditableColumn("Edit", new DataGridCellComponent(), new TextInputComponent(), content: true);

        Assert.Equal([true, true, false, true, true, true, true, true], grid.Columns.Select(static column => column.IsContent));
    }

    private static DataGridFilterComponent Filter(DataGridComponent grid, string key)
        => Assert.IsType<DataGridFilterComponent>(grid.Regions[$"{UIDataGridColumn.FilterRegionPrefix}:{key}"]);

    private static UIApplication Build<TView>(RecordingLoggerProvider log)
        where TView : UIViewBase, IUIViewDefinition, new()
    {
        using ServiceProvider services = new ServiceCollection().AddLogging(logging => logging.AddProvider(log)).BuildServiceProvider();

        return new UIApplicationBuilder()
            .ConfigureLocalization(options =>
            {
                options.ReportMissingWords = true;
                options.KeyPrefixes.Add("app.");
            })
            .Route<TView>("/grid")
            .Build(services);
    }

    private static string[] Unkeyed(UIApplication application)
        => [.. application.MissingWords!.Snapshot().Where(static word => word.Kind == UIMissingWordKind.Unkeyed).Select(static word => word.Key).Order(StringComparer.Ordinal)];

    /// <summary>A card grid: a caption to key, one that is a name, and one keyed, each with a filter and an entry in the chooser.</summary>
    private sealed class CaptionsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.grid.content-captions";

        public DataGridComponent Grid { get; } = new DataGridComponent("cards")
            .SetColumnChooser()
            .AddTextColumn("Cost", "Cost", sortable: true, filterable: true)
            .AddNumberColumn("AP", "Ap", filterable: true, content: true)
            .AddTextColumn("app.name", "Name", sortable: true, filterable: true);

        protected override IVisualComponent CreateContent()
            => Grid;
    }

    private sealed class ContentColumnsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.grid.content-columns";

        protected override IVisualComponent CreateContent()
            => new DataGridComponent()
                .SetColumnChooser()
                .AddTextColumn("Cost", "Cost", sortable: true, filterable: true)
                .AddNumberColumn("AP", "Ap", filterable: true)
                .AsContent(DataGridComponent.ColumnsProperty);
    }
}
