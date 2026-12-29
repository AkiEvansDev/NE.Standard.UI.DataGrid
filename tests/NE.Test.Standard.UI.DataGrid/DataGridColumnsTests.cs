using System.Linq;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.DataGrid;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.DataGrid;

/// <summary>
/// A column's icon and a column that starts hidden, from every verb that adds one, and the chooser that lists them; and the row's move
/// the grid inherits from the table.
/// </summary>
public sealed class DataGridColumnsTests
{
    [Fact]
    public void EveryAddingVerbTakesAnIconAndAHiddenStart()
    {
        DataGridComponent grid = new DataGridComponent()
            .AddTextColumn("Name", "Name", icon: UIGlyphs.Sort)
            .AddNumberColumn("AP", "Ap", icon: UIGlyphs.Sort, hidden: true)
            .AddMoneyColumn("Total", "Total", hidden: true)
            .AddDateColumn("Due", "Due", icon: UIGlyphs.Sort)
            .AddBooleanColumn("Paid", "Paid", hidden: true);

        Assert.Equal([UIGlyphs.Sort, UIGlyphs.Sort, null, UIGlyphs.Sort, null], grid.Columns.Select(static column => column.Icon));
        Assert.Equal([false, true, true, false, true], grid.Columns.Select(static column => column.Hidden));
    }

    [Fact]
    public void TheChooserListsAHiddenColumnUncheckedWithTheColumnsIcon()
    {
        DataGridComponent grid = new DataGridComponent()
            .SetColumnChooser()
            .AddNumberColumn("AP", "Ap", icon: UIGlyphs.Sort)
            .AddNumberColumn("SPD", "Speed")
            .HideColumn("Speed")
            .SetColumnIcon("Ap", UIGlyphs.Sort, UIThemeColor.FromStyle(UIColorStyle.Danger));

        MenuItem[] entries = [.. Assert.IsType<MenuComponent>(grid.Regions[DataGridComponent.ColumnsRegionName]).Items!.Cast<MenuItem>()];

        Assert.Equal([true, false], entries.Select(static entry => entry.Checked == true));
        Assert.Equal(UIGlyphs.Sort, entries[0].Icon);
        Assert.Equal(UIThemeColor.FromStyle(UIColorStyle.Danger), entries[0].IconColor);
        Assert.Null(entries[1].Icon);
    }

    [Fact]
    public void AGridsRowMovesWithItsKeyAndTheIndexItTakes()
    {
        DataGridComponent grid = new DataGridComponent().SetDraggable(true).AddTextColumn("Name", "Name").OnItemMoveWithItemKey("MoveRow");

        UIEvent move = Assert.Single(grid.RowTemplate!.Events, static candidate => candidate.Name == EventNames.Move);

        Assert.Equal("MoveRow", move.Action.Command);
        Assert.Equal(UIActionArgumentKind.CurrentItemKey, move.Action.Arguments["id"].Kind);
        Assert.Equal(UIActionArgumentKind.EventValue, move.Action.Arguments["index"].Kind);
        Assert.True(grid.Draggable);
    }

    [Fact]
    public void ALeadingDetailColumnPinsWithTheFirstPinnedColumnBesideIt()
    {
        DataGridComponent grid = new DataGridComponent()
            .AddDetailColumn()
            .AddTextColumn("ID", "Id", pinned: true)
            .AddTextColumn("Name", "Name");

        Assert.Equal([true, true, false], grid.Columns.Select(static column => column.Pinned));
    }

    [Fact]
    public void AnUntitledColumnsFilterFallsBackToItsPathAndNamesItsFields()
    {
        DataGridComponent grid = new DataGridComponent()
            .AddNumberColumn(string.Empty, "Ap", filterable: true);
        DataGridFilterComponent filter = Assert.IsType<DataGridFilterComponent>(grid.Regions[$"{UIDataGridColumn.FilterRegionPrefix}:Ap"]);
        IAccessibleNameComponent[] fields = [.. filter.Children.OfType<IAccessibleNameComponent>()];

        Assert.Equal("Ap", filter.Title?.Key);
        Assert.Equal(2, fields.Length);
        Assert.All(fields, static field => Assert.False(string.IsNullOrEmpty(field.AccessibleName?.Key)));
    }

    [Fact]
    public void TypedExpressionSortPathsConfigureTemplateAndEditableColumns()
    {
        DataGridComponent grid = new DataGridComponent()
            .AddColumn<TypedGridRow>("Score", new TextComponent(), static x => x.Metrics.Score)
            .AddEditableColumn<TypedGridRow, TextInputComponent>("Label", new TextComponent(), new TextInputComponent().BindValue<TypedGridRow>(static x => x.Metrics.Label, UIBindingScope.Relative), static x => x.Metrics.Label);

        UIDataGridColumn first = Assert.IsType<UIDataGridColumn>(grid.Columns[0]);
        UIDataGridColumn second = Assert.IsType<UIDataGridColumn>(grid.Columns[1]);

        Assert.Equal("Metrics.Score", first.SortPath);
        Assert.True(first.Sortable);
        Assert.Equal("Metrics.Label", second.SortPath);
        Assert.Equal("Metrics.Label", second.EditPath);
        Assert.True(second.Sortable);
        Assert.True(second.Editable);
    }

    [Fact]
    public void SetDefaultsMergesColumnsChooserSearchPagerAndCellEditOnDataGrid()
    {
        DataGridComponent? compiledGrid = null;
        DataGridDefaultsView.Factory = () =>
        {
            DataGridComponent child = new DataGridComponent("grid")
                .AddColumn("Child Badge", new TextComponent())
                .AddTextColumn("Name", "Name", sortable: true, editable: true);
            compiledGrid = child;

            return new NE.Standard.UI.Components.BuiltIns.Layouts.ContainerComponent()
                .SetDefaults<DataGridComponent>(static grid => grid
                    .SetColumnChooser()
                    .SetSearch("Name")
                    .SetSearchPlaceholder("Find item")
                    .OnCellEdit(nameof(DataGridDefaultsController.SaveCell))
                    .AddColumn("Default Tag", new TextComponent()))
                .AddChild(child);
        };

        using Microsoft.Extensions.DependencyInjection.ServiceProvider provider = Microsoft.Extensions.DependencyInjection.ServiceCollectionContainerBuilderExtensions.BuildServiceProvider(new Microsoft.Extensions.DependencyInjection.ServiceCollection());
        NE.Standard.UI.Application.UIApplicationBuilder builder = new();
        _ = builder.Route<DataGridDefaultsView, DataGridDefaultsController>("/defaults");
        _ = builder.Build(provider);

        Assert.NotNull(compiledGrid);
        Assert.Equal(3, compiledGrid.Columns.Count);
        Assert.Equal("Name", compiledGrid.SearchPath);
        Assert.True(compiledGrid.ColumnChooser);

        MenuItem[] chooserEntries = [.. Assert.IsType<MenuComponent>(compiledGrid.Regions[DataGridComponent.ColumnsRegionName]).Items!.Cast<MenuItem>()];
        Assert.Equal(3, chooserEntries.Length);

        DataGridFilterComponent searchFilter = Assert.IsType<DataGridFilterComponent>(compiledGrid.Regions[DataGridComponent.SearchRegionName]);
        TextInputComponent searchInput = Assert.IsType<TextInputComponent>(Assert.Single(searchFilter.Children));
        Assert.Equal("Find item", searchInput.Placeholder?.Key);

        IVisualComponent nameEditor = ((ITemplatedComponent)compiledGrid).Templates[$"{UIDataGridColumn.EditTemplatePrefix}:Name"];
        UIEvent editEvent = Assert.Single(nameEditor.Events, static e => e.Name == DataGridEvents.CellEdit);
        Assert.Equal(nameof(DataGridDefaultsController.SaveCell), editEvent.Action.Command);
    }

    private sealed class DataGridDefaultsView : NE.Standard.UI.Authoring.Views.UIViewBase, NE.Standard.UI.Authoring.Views.IUIViewDefinition
    {
        public static System.Func<IVisualComponent>? Factory { get; set; }

        public static string ViewKey => "test.datagrid-defaults";

        protected override IVisualComponent CreateContent()
            => Factory!();
    }

    private sealed class DataGridDefaultsController : NE.Standard.UI.Controllers.UIControllerBase
    {
        [NE.Standard.UI.Primitives.Annotations.UICommand]
        public void SaveCell(string id, string column)
        {
            _ = id;
            _ = column;
        }
    }

    private sealed record TypedGridRow(TypedGridMetrics Metrics);

    private sealed record TypedGridMetrics(int Score, string Label);
}
