using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.DataGrid;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.DataGrid;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.DataGrid;

/// <summary>
/// A filter's caption in the band's flyout is its column's, marked with the author's key as the column's header is, so a language
/// switch writes it again rather than looking up the words it was already translated to.
/// </summary>
public sealed class DataGridFilterWordsTests
{
    private const string Route = "/grid";
    private const string ContentRoute = "/content-grid";

    [Fact]
    public async Task AFiltersCaptionIsMarkedWithItsColumnsKeyAndShowsItsWords()
    {
        var html = await RenderAsync(Route);
        var start = html.IndexOf($"class=\"{DataGridFilterRenderer.TitleClassName}\"", StringComparison.Ordinal);

        Assert.True(start >= 0, "No filter caption in the render.");

        var caption = html[html.LastIndexOf('<', start, StringComparison.Ordinal)..];
        var tag = caption[..(caption.IndexOf('>', StringComparison.Ordinal) + 1)];

        Assert.Contains(WebAttributes.Words, tag, StringComparison.Ordinal);
        Assert.Contains("test.subscription", tag, StringComparison.Ordinal);
        Assert.StartsWith("Subscription</span>", caption[tag.Length..], StringComparison.Ordinal);
    }

    /// <summary>
    /// A content caption equal to a key is shown as written in the filter and in the header's sort name, and neither is marked for a
    /// switch to look it up.
    /// </summary>
    [Fact]
    public async Task AContentCaptionIsShownAsWrittenInTheFilterAndTheSortName()
    {
        var html = await RenderAsync(ContentRoute);
        var start = html.IndexOf($"class=\"{DataGridFilterRenderer.TitleClassName}\"", StringComparison.Ordinal);
        var caption = html[html.LastIndexOf('<', start, StringComparison.Ordinal)..];
        var tag = caption[..(caption.IndexOf('>', StringComparison.Ordinal) + 1)];

        Assert.DoesNotContain(WebAttributes.Words, tag, StringComparison.Ordinal);
        Assert.StartsWith("test.subscription</span>", caption[tag.Length..], StringComparison.Ordinal);
        Assert.DoesNotContain("Subscription", html, StringComparison.Ordinal);
    }

    private static Task<string> RenderAsync(string route)
        => RenderedView.RenderRouteAsync<FilterWordsWebStartup, FilterWordsUIStartup>(route, services: static services => _ = services.AddDataGrid());

    /// <summary>Two languages, so a caption is marked for a switch, and English words unlike their key.</summary>
    private sealed class FilterWordsUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.AddLocalizationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["en"] = new Dictionary<string, string> { ["test.subscription"] = "Subscription" },
                ["ru"] = new Dictionary<string, string> { ["test.subscription"] = "Подписка" }
            });

            _ = application.Route<FilterWordsView, FilterWordsController>(Route);
            _ = application.Route<ContentCaptionView, FilterWordsController>(ContentRoute);
        }
    }

    private sealed class FilterWordsWebStartup : WebStartupBase<FilterWordsUIStartup>;

    private sealed class FilterWordsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.grid.filter-words";

        protected override IVisualComponent CreateContent()
            => new DataGridComponent().AddTextColumn("test.subscription", "Number", sortable: true, filterable: true);
    }

    private sealed class ContentCaptionView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.grid.content-caption";

        protected override IVisualComponent CreateContent()
            => new DataGridComponent().AddTextColumn("test.subscription", "Number", sortable: true, filterable: true, content: true);
    }

    private sealed class FilterWordsController : UIControllerBase;
}
