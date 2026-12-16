using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.DataGrid;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.DataGrid;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.DataGrid;

/// <summary>
/// A typed column's editor configured with rules (<c>configureEditor</c>), the row property each editable column's editor writes,
/// and the grid's root naming the columns whose editors carry rules, for the client to judge a closed cell by.
/// </summary>
public sealed class DataGridCellRulesTests
{
    private const string Route = "/rules";

    [Fact]
    public void AnEditableColumnKnowsThePropertyItsEditorWrites()
    {
        DataGridComponent grid = new DataGridComponent()
            .AddNumberColumn("Servers", "Servers", editable: true)
            .AddTextColumn("Name", "Name", sortable: true)
            .AddEditableColumn("Customer", new TextComponent(), new TextInputComponent().BindValue("Customer", UIBindingScope.Relative), sortPath: "CustomerName")
            .AddEditableColumn("Free", new TextComponent(), new TextInputComponent());

        Assert.Equal(["Servers", null, "Customer", null], grid.Columns.OfType<UIDataGridColumn>().Select(static column => column.EditPath));
    }

    [Fact]
    public void AnEditorIsConfiguredOnlyOnAnEditableColumn()
        => Assert.Throws<ArgumentException>(() => new DataGridComponent().AddNumberColumn("Servers", "Servers", configureEditor: static editor => editor.SetMax(10)));

    [Fact]
    public async Task TheRootNamesTheColumnsWhoseEditorsCarryRulesAndNoOther()
    {
        var html = await RenderAsync();
        var root = html[html.LastIndexOf('<', html.IndexOf("ui-data-grid", StringComparison.Ordinal), StringComparison.Ordinal)..html.IndexOf('>', html.IndexOf("ui-data-grid", StringComparison.Ordinal), StringComparison.Ordinal)];
        var at = root.IndexOf(DataGridComponentRenderer.RulesAttribute + "=\"", StringComparison.Ordinal);

        Assert.True(at >= 0, "No rules on the grid's root.");

        var start = at + DataGridComponentRenderer.RulesAttribute.Length + 2;
        var json = System.Net.WebUtility.HtmlDecode(root[start..root.IndexOf('"', start, StringComparison.Ordinal)]);

        using JsonDocument rules = JsonDocument.Parse(json);

        Assert.Equal(["Note", "Servers"], rules.RootElement.EnumerateObject().Select(static entry => entry.Name).Order(StringComparer.Ordinal));
        Assert.Equal("Servers", rules.RootElement.GetProperty("Servers").GetProperty("path").GetString());
        Assert.True(rules.RootElement.GetProperty("Servers").GetProperty("editor").GetInt32() > 0);
    }

    private static Task<string> RenderAsync()
        => RenderedView.RenderRouteAsync<RulesWebStartup, RulesUIStartup>(Route, services: static services => _ = services.AddDataGrid());

    private sealed class RulesUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
            => _ = application.Route<RulesView, RulesController>(Route);
    }

    private sealed class RulesWebStartup : WebStartupBase<RulesUIStartup>;

    /// <summary>
    /// A grid with a typed column whose editor carries a rule, a template column whose bound editor carries one, and an editable
    /// column with none.
    /// </summary>
    private sealed class RulesView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.grid.rules";

        protected override IVisualComponent CreateContent()
            => new DataGridComponent()
                .AddNumberColumn("Servers", "Servers", editable: true, configureEditor: static editor => editor.Validate(UIValidationTrigger.Change, UIComparisonOperator.Greater, 0, "At least one."))
                .AddTextColumn("Name", nameof(TextItem.Title), sortable: true, editable: true)
                .AddEditableColumn("Note", new TextComponent(), new TextInputComponent()
                    .BindValue("Note", UIBindingScope.Relative)
                    .Required("A note.", severity: UIValidationSeverity.Info),
                    key: "Note"
                )
                .SetItems([new TextItem { Id = "one", Title = "One" }]);
    }

    private sealed class RulesController : UIControllerBase;
}
