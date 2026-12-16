using System;
using System.Threading.Tasks;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.DataGrid;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.DataGrid;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.DataGrid;

/// <summary>A grid's own parts are presses — its sorting captions, its editors — so a link may not hold one.</summary>
public sealed class DataGridLinkTests
{
    private const string Route = "/grid-link";

    [Fact]
    public async Task ALinkHoldingAGridIsRefused()
    {
        Exception exception = await Assert.ThrowsAnyAsync<Exception>(static () => RenderedView.RenderRouteAsync<LinkWebStartup, LinkUIStartup>(Route, services: static services => _ = services.AddDataGrid()));
        var messages = string.Empty;

        for (Exception? at = exception; at is not null; at = at.InnerException)
            messages += at.Message + "\n";

        Assert.Contains("'card' links to an address and holds 'orders'", messages, StringComparison.Ordinal);
    }

    private sealed class LinkUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
            => _ = application.Route<LinkView, LinkController>(Route);
    }

    private sealed class LinkWebStartup : WebStartupBase<LinkUIStartup>;

    private sealed class LinkView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.grid.link";

        protected override IVisualComponent CreateContent()
            => new CardComponent("card")
                .SetUrl("/orders")
                .SetContent(new DataGridComponent("orders")
                    .AddTextColumn("Name", nameof(TextItem.Title), sortable: true)
                    .SetItems([new TextItem { Id = "one", Title = "One" }])
                );
    }

    private sealed class LinkController : UIControllerBase;
}
