using System;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.DataGrid;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.DataGrid;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.DataGrid;

/// <summary>A filter is a container, and draws the surface and border it is given as the core's containers draw theirs.</summary>
public sealed class DataGridFilterChromeTests
{
    private const string Route = "/filter-chrome";

    [Fact]
    public async Task AFilterDrawsItsPaddingAndBackground()
    {
        var html = await RenderedView.RenderRouteAsync<ChromeWebStartup, ChromeUIStartup>(Route, services: static services => _ = services.AddDataGrid());
        var filter = RenderedView.FirstTag(RenderedView.From(html, "ui-data-grid__filter"));

        Assert.Contains("--ui-padding:", filter, StringComparison.Ordinal);
        Assert.Contains("--ui-surface-color:", filter, StringComparison.Ordinal);
    }

    private sealed class ChromeUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
            => application.Route<ChromeView, ChromeController>(Route);
    }

    private sealed class ChromeWebStartup : WebStartupBase<ChromeUIStartup>;

    private sealed class ChromeController : UIControllerBase;

    private sealed class ChromeView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.grid.filter-chrome";

        protected override IVisualComponent CreateContent()
            => new DataGridFilterComponent()
                .SetProperty("Name")
                .SetPadding(UIThickness.All(8, 8, 8, 8))
                .SetBackground(UIThemeColor.Primary)
                .AddChild(new TextInputComponent());
    }
}
