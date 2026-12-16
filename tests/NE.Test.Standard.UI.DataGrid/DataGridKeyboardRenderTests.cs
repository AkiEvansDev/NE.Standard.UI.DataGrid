using System;
using System.Threading.Tasks;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.DataGrid;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.DataGrid;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.DataGrid;

/// <summary>
/// The grid from the keyboard (issue #92): a grid to a screen reader whatever its rows do, the one stop of the Tab order — a sorting
/// caption and a resize handle focusable but out of it, reached through the header's own keyboard.
/// </summary>
public sealed class DataGridKeyboardRenderTests
{
    private const string Route = "/keys";
    private const string BoxesRoute = "/boxes";
    private const string DetailAndBoxesRoute = "/detail-boxes";

    [Fact]
    public async Task AGridThatChoosesNothingIsAGridOfGridCells()
    {
        var html = await RenderAsync();
        var root = TagAt(html, "ui-data-grid");

        Assert.Contains("role=\"grid\"", root, StringComparison.Ordinal);
        Assert.Contains("tabindex=\"0\"", root, StringComparison.Ordinal);
        Assert.Contains("role=\"gridcell\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("role=\"cell\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASortingCaptionAndAResizeHandleAreOutOfTheTabOrder()
    {
        var html = await RenderAsync();
        var caption = TagAt(html, $"{DataGridComponentRenderer.SortAttribute}=");
        var header = html[html.IndexOf("ui-table__header", StringComparison.Ordinal)..html.IndexOf("ui-table__host", StringComparison.Ordinal)];

        Assert.Contains("role=\"columnheader\"", caption, StringComparison.Ordinal);
        Assert.Contains("tabindex=\"-1\"", caption, StringComparison.Ordinal);
        Assert.Contains("aria-sort=\"none\"", caption, StringComparison.Ordinal);
        // The caption is the header's name, as every column's; what a press does is said after it.
        Assert.Contains("aria-description=\"Sort by Number\"", caption, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-label=", caption, StringComparison.Ordinal);
        Assert.Contains("tabindex=\"-1\"", TagAt(header, "ui-table__resizer"), StringComparison.Ordinal);
        Assert.DoesNotContain("tabindex=\"0\"", header, StringComparison.Ordinal);
    }

    /// <summary>The grid's own column of boxes never heads its rows: the first of the author's columns does, and names each row's box.</summary>
    [Fact]
    public async Task TheFirstAuthoredColumnHeadsTheRowsPastTheBoxes()
    {
        var html = await RenderedView.RenderRouteAsync<KeysWebStartup, KeysUIStartup>(BoxesRoute, services: static services => _ = services.AddDataGrid());
        var rows = html[html.IndexOf("ui-table__host", StringComparison.Ordinal)..];
        var header = rows[rows.IndexOf("role=\"rowheader\"", StringComparison.Ordinal)..];

        Assert.Contains(">one<", header[..header.IndexOf("role=\"", 1, StringComparison.Ordinal)], StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.TableSelect}", TagAt(rows, "role=\"gridcell\""), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheDetailChevronColumnStandsBeforeTheSelectionBoxes()
    {
        var html = await RenderedView.RenderRouteAsync<KeysWebStartup, KeysUIStartup>(DetailAndBoxesRoute, services: static services => _ = services.AddDataGrid());
        var root = TagAt(html, "ui-data-grid");

        Assert.Contains("--ui-table-columns: 36px 34px auto", root, StringComparison.Ordinal);

        var header = html[html.IndexOf("ui-table__header", StringComparison.Ordinal)..html.IndexOf("ui-table__host", StringComparison.Ordinal)];
        var detailHeaderIndex = header.IndexOf("data-ui-table-column-key=\"detail\"", StringComparison.Ordinal);
        var selectHeaderIndex = header.IndexOf("data-ui-table-column-key=\"selection\"", StringComparison.Ordinal);

        Assert.True(detailHeaderIndex >= 0 && selectHeaderIndex > detailHeaderIndex);

        var rows = html[html.IndexOf("ui-table__host", StringComparison.Ordinal)..];
        var detailCellIndex = rows.IndexOf("ui-data-grid__cell--detail", StringComparison.Ordinal);
        var selectCellIndex = rows.IndexOf(WebAttributes.TableSelect, StringComparison.Ordinal);

        Assert.True(detailCellIndex >= 0 && selectCellIndex > detailCellIndex);
    }

    [Fact]
    public async Task ADataGridInheritsScrollFadeAndGroundFadeOverlayByDefault()
    {
        var html = await RenderAsync();

        Assert.Contains(WebAttributes.ScrollFade, TagAt(html, "ui-table__host"), StringComparison.Ordinal);
        Assert.Contains("class=\"ui-table__fade-y\" aria-hidden=\"true\"", html, StringComparison.Ordinal);
    }

    /// <summary>The whole tag the first <paramref name="marker"/> stands in.</summary>
    private static string TagAt(string html, string marker)
    {
        var at = html.IndexOf(marker, StringComparison.Ordinal);

        Assert.True(at >= 0, $"No {marker} in the render.");

        return html[html.LastIndexOf('<', at, StringComparison.Ordinal)..(html.IndexOf('>', at, StringComparison.Ordinal) + 1)];
    }

    private static Task<string> RenderAsync()
        => RenderedView.RenderRouteAsync<KeysWebStartup, KeysUIStartup>(Route, services: static services => _ = services.AddDataGrid());

    private sealed class KeysUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.Route<KeysView, KeysController>(Route);
            _ = application.Route<BoxesView, KeysController>(BoxesRoute);
            _ = application.Route<DetailAndBoxesView, KeysController>(DetailAndBoxesRoute);
        }
    }

    private sealed class KeysWebStartup : WebStartupBase<KeysUIStartup>;

    /// <summary>A grid that sorts, sizes its columns and chooses nothing, over one row.</summary>
    private sealed class KeysView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.grid.keys";

        protected override IVisualComponent CreateContent()
            => new DataGridComponent()
                .AddTextColumn("Number", nameof(TextItem.Id), sortable: true)
                .AddTextColumn("Name", nameof(TextItem.Title), sortable: true)
                .SetResizableColumns(true)
                .SetItems([new TextItem { Id = "one", Title = "One" }]);
    }

    /// <summary>The same grid choosing its rows by its column of boxes.</summary>
    private sealed class BoxesView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.grid.boxes";

        protected override IVisualComponent CreateContent()
            => new DataGridComponent()
                .AddTextColumn("Number", nameof(TextItem.Id), sortable: true)
                .AddTextColumn("Name", nameof(TextItem.Title), sortable: true)
                .SetSelectionMode(UISelectionMode.Many)
                .SetItems([new TextItem { Id = "one", Title = "One" }]);
    }

    private sealed class DetailAndBoxesView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.grid.detail-boxes";

        protected override IVisualComponent CreateContent()
            => new DataGridComponent()
                .AddDetailColumn()
                .SetDetailTemplate(new TextComponent().BindTitle<TextItem>(static x => x.Title, NE.Standard.UI.Primitives.Binding.UIBindingScope.Relative))
                .AddTextColumn("Number", nameof(TextItem.Id), sortable: true)
                .SetSelectionMode(UISelectionMode.Many)
                .SetItems([new TextItem { Id = "one", Title = "One" }]);
    }

    private sealed class KeysController : UIControllerBase;
}
