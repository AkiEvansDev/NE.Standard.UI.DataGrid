using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Client;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.DataGrid;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Testing;
using Xunit;

namespace NE.Test.Standard.UI.DataGrid;

/// <summary>Verifies that <see cref="DataGridComponent"/> rows expose active cells while excluding inactive editors, collapsed detail rows and hidden columns.</summary>
public sealed partial class DataGridClientRowSlotTests
{
    private const string Route = "/grid-slots";

    [Fact]
    public async Task RowLookupExcludesInactiveEditorsCollapsedDetailAndHiddenColumnsWhileKeepingExplicitSlotAccess()
    {
        await using UITestApp app = UITestApp.Create<GridSlotStartup>(
            services => services.AddTransient(_ => new GridSlotController())
        );
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);

        UIClientRow row = page.Component("orders").Row("o1");

        // Editable column's visible cell wins cleanly without colliding with edit:Title or collapsed detail.
        UIClientComponent titleCell = row.ComponentBoundTo<OrderRow>(static x => x.Title);
        Assert.Equal("Alpha", titleCell.Title);

        // Tier-gated column is visible at Xxl and excluded below Xl.
        Assert.Equal("North", row.Component("region-cell").Title);
        page.SetResponsiveTier(UIResponsiveTier.Sm);
        _ = Assert.Throws<InvalidOperationException>(() => row.Component("region-cell"));

        // Hidden column, collapsed detail and inactive editor are excluded from row lookup, yet reachable through row.Slot(...).
        _ = Assert.Throws<InvalidOperationException>(() => row.Component("secret-cell"));
        _ = Assert.Throws<InvalidOperationException>(() => row.Component("detail-note"));

        Assert.NotNull(row.Slot("column:Secret"));
        Assert.NotNull(row.Slot("edit:Title"));
        UIClientComponent? detailSlot = row.Slot(DataGridComponent.DetailTemplateKey);
        Assert.NotNull(detailSlot);
        Assert.Equal("Alpha", detailSlot.Component("detail-note").Title);
    }

    internal sealed class OrderRow(string id, string title, string region, string secret) : RecursiveObservable, IBindableItem
    {
        public string Id { get; } = id;

        public string Title { get; } = title;

        public string Region { get; } = region;

        public string Secret { get; } = secret;
    }

    internal sealed class GridSlotStartup : UIStartupBase
    {
        protected override void ConfigureServices(IServiceCollection services)
        {
        }

        protected override void ConfigureApplication(UIApplicationBuilder app)
            => _ = app.Route<GridSlotView, GridSlotController>(Route);
    }

    internal sealed partial class GridSlotController : UIControllerBase
    {
        [RecursiveMember(false)]
        public RecursiveCollection<OrderRow> Orders { get; } =
        [
            new("o1", "Alpha", "North", "S-100")
        ];

        public string? LastEditedCell { get; private set; }

        [UICommand]
        public void OnCellEdited(string id, string column)
            => LastEditedCell = $"{id}:{column}";
    }

    internal sealed class GridSlotView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.datagrid.row-slots";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new DataGridComponent("orders")
                    .SetAccessibleName("Orders")
                    .BindItems<GridSlotController>(static x => x.Orders)
                    .AddDetailColumn()
                    .AddTextColumn<OrderRow>("Title", static x => x.Title, sortable: true, editable: true, content: true)
                    .OnCellEdit(nameof(GridSlotController.OnCellEdited))
                    .AddColumn(
                        "Region",
                        new TextComponent("region-cell").BindTitle(nameof(OrderRow.Region), UIBindingScope.Relative).AsContent(ITextBaseComponent.TitleProperty),
                        static (OrderRow x) => x.Region,
                        width: UIGridUnit.Star(),
                        key: "Region",
                        content: true
                    )
                    .HideColumnBelow("Region", UIResponsiveTier.Xl)
                    .AddColumn(
                        "Secret",
                        new TextComponent("secret-cell").BindTitle(nameof(OrderRow.Secret), UIBindingScope.Relative).AsContent(ITextBaseComponent.TitleProperty),
                        static (OrderRow x) => x.Secret,
                        width: UIGridUnit.Star(),
                        key: "Secret",
                        hidden: true,
                        content: true
                    )
                    .SetDetailTemplate(new TextComponent("detail-note").BindTitle(nameof(OrderRow.Title), UIBindingScope.Relative).AsContent(ITextBaseComponent.TitleProperty))
                );
    }
}
