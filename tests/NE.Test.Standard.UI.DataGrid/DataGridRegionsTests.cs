using System;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.DataGrid;
using NE.Standard.UI.Primitives.Items;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.DataGrid;

/// <summary>
/// The grid's parts outside its rows — the band's search, filters and chooser, the header's checkbox — are regions, not template
/// variants, which are compiled in a row's scope and would ask for a row's key where none stands.
/// </summary>
public sealed class DataGridRegionsTests
{
    [Fact]
    public void PartsOutsideTheRowsAreRegions()
    {
        DataGridComponent grid = new DataGridComponent()
            .SetSelectionMode(UISelectionMode.Many)
            .SetSearch("Name")
            .AddTextColumn("Name", "Name", sortable: true, filterable: true)
            .AddBooleanColumn("Paid", "Paid", filterable: true)
            .SetColumnChooser();

        string[] names = [DataGridComponent.SearchRegionName, DataGridComponent.ColumnsRegionName, DataGridComponent.SelectAllRegionName, "filter:Name", "filter:Paid"];

        foreach (var name in names)
        {
            Assert.True(grid.Regions.ContainsKey(name), name);
            Assert.False(((ITemplatedComponent)grid).Templates.ContainsKey(name), name);
        }
    }

    /// <summary>The pager is the framework's, aimed at the grid, and there only while a windowed grid pages, in whichever order it was said.</summary>
    [Fact]
    public void APagingGridHoldsTheFrameworksPagerAimedAtItself()
    {
        DataGridComponent paged = new DataGridComponent("orders").SetPaging(true).BindSource("Orders").ConfigurePager(pager => pager.SetMode(UIPagerMode.Compact));
        DataGridComponent bound = new DataGridComponent().BindSource("Orders").Bind(IItemsHostComponent.PagingProperty, "Paged");

        PagerComponent pager = Assert.IsType<PagerComponent>(paged.Regions[DataGridComponent.PagerRegionName]);

        Assert.Equal("orders", pager.Target);
        Assert.Equal(UIPagerMode.Compact, pager.Mode);
        Assert.True(bound.Regions.ContainsKey(DataGridComponent.PagerRegionName));
        Assert.False(new DataGridComponent().BindSource("Orders").Regions.ContainsKey(DataGridComponent.PagerRegionName));
        Assert.False(new DataGridComponent().SetPaging(true).Regions.ContainsKey(DataGridComponent.PagerRegionName));
    }

    [Fact]
    public void SearchBoxIsBuiltInByDefaultAndPlaceholderUpdatesBeforeOrAfterSetSearch()
    {
        DataGridComponent builtIn = new();
        DataGridComponent plain = new DataGridComponent().SetSearch("Name");
        DataGridComponent before = new DataGridComponent().SetSearchPlaceholder("people.search").SetSearch("Name");
        DataGridComponent after = new DataGridComponent().SetSearch("Name").SetSearchPlaceholder("people.search");

        Assert.Equal("ui.grid.search", SearchField(builtIn).Placeholder);
        Assert.Null(((DataGridFilterComponent)builtIn.Regions[DataGridComponent.SearchRegionName]).Property);
        Assert.Equal("Name", ((DataGridFilterComponent)plain.Regions[DataGridComponent.SearchRegionName]).Property);
        Assert.Equal("ui.grid.search", SearchField(plain).Placeholder);
        Assert.Equal("people.search", SearchField(before).Placeholder);
        Assert.Equal("people.search", SearchField(after).Placeholder);
    }

    /// <summary>The placeholder is a phrase, so a key takes its arguments; one with no words is refused, as an empty text was.</summary>
    [Fact]
    public void SearchPlaceholderTakesAPhraseAndRefusesNoWords()
    {
        UIPhrase phrase = UIPhrase.Of("people.search-in", ("count", 12));

        Assert.Equal(phrase, SearchField(new DataGridComponent().SetSearch("Name").SetSearchPlaceholder(phrase)).Placeholder);
        _ = Assert.Throws<ArgumentException>(() => new DataGridComponent().SetSearchPlaceholder(" "));
    }

    [Fact]
    public void FilterFlyoutInputsUseSmallSize()
    {
        DataGridComponent grid = new DataGridComponent()
            .AddTextColumn("Name", "Name", sortable: true, filterable: true)
            .AddNumberColumn("Count", "Count", filterable: true)
            .AddDateColumn("Created", "Created", filterable: true)
            .AddBooleanColumn("Paid", "Paid", filterable: true);

        foreach (var filterRegion in new[] { "filter:Name", "filter:Count", "filter:Created", "filter:Paid" })
        {
            IContainerComponent filter = Assert.IsType<IContainerComponent>(grid.Regions[filterRegion], exactMatch: false);

            foreach (IVisualComponent child in filter.Children)
            {
                ISizedInputComponent input = Assert.IsType<ISizedInputComponent>(child, exactMatch: false);
                Assert.Equal(UISize.Small, input.Size);
            }
        }
    }

    private static IPlaceholderInputComponent SearchField(DataGridComponent grid)
        => Assert.IsType<IPlaceholderInputComponent>(Assert.Single(((IContainerComponent)grid.Regions[DataGridComponent.SearchRegionName]).Children), exactMatch: false);
}
