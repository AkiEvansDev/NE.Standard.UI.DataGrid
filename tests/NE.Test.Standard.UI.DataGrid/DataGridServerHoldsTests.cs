using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Items;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.DataGrid;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Items;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Testing;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.DataGrid;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.DataGrid;

/// <summary>A row the grids below show: what its columns name, and a member no column, path or template reads.</summary>
internal sealed partial class HeldRow(string id) : RecursiveObservable, IBindableItem
{
    public string Id { get; init; } = id;

    [RecursiveMember]
    public partial string Name { get; set; } = "Saved";

    [RecursiveMember]
    public partial string? Plan { get; set; }

    [RecursiveMember]
    public partial string? Note { get; set; }

    [RecursiveMember]
    public partial string? Secret { get; set; }
}

internal sealed partial class HeldSettings : RecursiveObservable
{
    [RecursiveMember]
    public partial bool CanEdit { get; set; }
}

internal sealed partial class HeldGridController : UIControllerBase
{
    [RecursiveMember]
    public partial bool CanEdit { get; set; }

    [RecursiveMember]
    public partial bool EditorOpen { get; set; }

    [RecursiveMember(false)]
    public HeldSettings Settings { get; } = new();

    [RecursiveMember(false)]
    public RecursiveCollection<HeldRow> Rows { get; } = [new HeldRow("one")];

    public int Edits { get; private set; }

    public string? Edited { get; private set; }

    [UICommand]
    internal void Edit(string id, string column)
    {
        Edits++;
        Edited = $"{id}/{column}";
    }
}

/// <summary>
/// Grids that edit their names: closed by a bound Editable, by a static one, by one bound in the grid's own context, by the editor's
/// own static Enabled under a bound Editable, and by the editor's own bound Enabled under an open grid.
/// </summary>
internal sealed class HeldGridView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.grid.held";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(Grid("bound").BindEditable(nameof(HeldGridController.CanEdit)))
            .AddChild(Grid("static").SetEditable(false))
            .AddChild(new ContainerComponent()
                .BindContext(nameof(HeldGridController.Settings))
                .AddChild(Grid("relative").BindEditable(nameof(HeldSettings.CanEdit), UIBindingScope.Relative))
            )
            .AddChild(Grid("closed-editor", static editor => editor.SetEnabled(false)).BindEditable(nameof(HeldGridController.CanEdit)))
            .AddChild(Grid("own-editor", static editor => editor.Bind(IVisualComponent.EnabledProperty, nameof(HeldGridController.EditorOpen))))
            .AddChild(ReconfiguredGrid("reclosed-after-bind", reopen: false))
            .AddChild(ReconfiguredGrid("reclosed-after-optional-bind", reopen: false, optional: true))
            .AddChild(ReconfiguredGrid("reopened-after-bind", reopen: true));

    // The editable column comes before Editable is said, as an author may write it.
    private static DataGridComponent Grid(string id, Action<TextInputComponent>? configureEditor = null)
        => new DataGridComponent(id)
            .BindItems(nameof(HeldGridController.Rows))
            .AddTextColumn("Name", nameof(HeldRow.Name), sortable: true, editable: true, configureEditor: configureEditor)
            .OnCellEdit(nameof(HeldGridController.Edit));

    private static DataGridComponent ReconfiguredGrid(string id, bool reopen, bool optional = false)
    {
        DataGridComponent grid = Grid(id);
        _ = optional
            ? grid.Bind(DataGridComponent.EditableProperty, nameof(HeldGridController.CanEdit), optional: true)
            : grid.BindEditable(nameof(HeldGridController.CanEdit));
        _ = grid.Regions;

        if (optional)
            _ = grid.Unbind(DataGridComponent.EditableProperty);

        return grid.SetEditable(reopen);
    }
}

/// <summary>
/// What the grid holds on the server, not only in its client: a closed grid's editors refuse a forged value and its cell-edit command,
/// and a row carries what the grid's columns and paths name, nothing more.
/// </summary>
public sealed class DataGridServerHoldsTests
{
    private const string Route = "/held";
    private const string RowsRoute = "/held-rows";

    [Theory]
    [InlineData("bound")]
    [InlineData("relative")]
    public async Task ABoundEditableOffRefusesAForgedEditAndItsCommand(string gridId)
    {
        await using UITestApp app = UITestApp.Create<HeldUIStartup>();
        (IUIHost host, RuntimeResolution resolution) = await AttachAsync(app);
        HeldGridController controller = Assert.IsType<HeldGridController>(resolution.Runtime!.Controller);
        UIComponentId editor = EditorOf(resolution.ViewResolution.View, gridId);

        _ = await WriteAsync(host, resolution, editor, "Forged");
        _ = await RaiseAsync(host, resolution, editor);

        Assert.Equal("Saved", controller.Rows[0].Name);
        Assert.Equal(0, controller.Edits);

        controller.CanEdit = true;
        controller.Settings.CanEdit = true;

        _ = await WriteAsync(host, resolution, editor, "Typed");
        _ = await RaiseAsync(host, resolution, editor);

        Assert.Equal("Typed", controller.Rows[0].Name);
        Assert.Equal(1, controller.Edits);
        Assert.Equal("one/Name", controller.Edited);
    }

    [Fact]
    public async Task AStaticEditableOffRefusesAForgedEditAndItsCommand()
    {
        await using UITestApp app = UITestApp.Create<HeldUIStartup>();
        (IUIHost host, RuntimeResolution resolution) = await AttachAsync(app);
        HeldGridController controller = Assert.IsType<HeldGridController>(resolution.Runtime!.Controller);
        UIComponentId editor = EditorOf(resolution.ViewResolution.View, "static");

        _ = await WriteAsync(host, resolution, editor, "Forged");
        _ = await RaiseAsync(host, resolution, editor);

        Assert.Equal("Saved", controller.Rows[0].Name);
        Assert.Equal(0, controller.Edits);
    }

    [Fact]
    public async Task AnEditorItsAuthorClosedStaysClosedUnderABoundEditableThatOpens()
    {
        await using UITestApp app = UITestApp.Create<HeldUIStartup>();
        (IUIHost host, RuntimeResolution resolution) = await AttachAsync(app);
        HeldGridController controller = Assert.IsType<HeldGridController>(resolution.Runtime!.Controller);
        UIComponentId editor = EditorOf(resolution.ViewResolution.View, "closed-editor");

        controller.CanEdit = true;

        _ = await WriteAsync(host, resolution, editor, "Forged");
        _ = await RaiseAsync(host, resolution, editor);

        Assert.Equal("Saved", controller.Rows[0].Name);
        Assert.Equal(0, controller.Edits);
    }

    [Fact]
    public async Task AnEditorsOwnBoundEnabledHoldsUnderAnOpenGrid()
    {
        await using UITestApp app = UITestApp.Create<HeldUIStartup>();
        (IUIHost host, RuntimeResolution resolution) = await AttachAsync(app);
        HeldGridController controller = Assert.IsType<HeldGridController>(resolution.Runtime!.Controller);
        UIComponentId editor = EditorOf(resolution.ViewResolution.View, "own-editor");

        _ = await WriteAsync(host, resolution, editor, "Forged");
        _ = await RaiseAsync(host, resolution, editor);

        Assert.Equal("Saved", controller.Rows[0].Name);
        Assert.Equal(0, controller.Edits);

        controller.EditorOpen = true;

        _ = await WriteAsync(host, resolution, editor, "Typed");
        _ = await RaiseAsync(host, resolution, editor);

        Assert.Equal("Typed", controller.Rows[0].Name);
        Assert.Equal(1, controller.Edits);
    }

    /// <summary>A bound Editable reaches its editors as the author bound it: a source without the path is still expected.</summary>
    [Fact]
    public void AnOptionalBoundEditableStaysOptionalOnItsEditors()
    {
        DataGridComponent grid = new DataGridComponent().AddTextColumn("Name", "Name", sortable: true, editable: true).Bind(DataGridComponent.EditableProperty, "CanEdit", optional: true);
        IVisualComponent editor = ((ITemplatedComponent)grid).Templates["edit:Name"];

        _ = grid.Regions;

        UIBinding enabled = Assert.Single(editor.Bindings, static binding => binding.Target == IVisualComponent.EnabledProperty);

        Assert.True(enabled.Optional);
    }

    /// <summary>An editor binding its own Enabled under an Editable that is off or bound is refused as the view compiles: one Enabled holds one of them only.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnEditorsOwnBindingUnderAClosingEditableIsRefused(bool bound)
    {
        DataGridComponent grid = new DataGridComponent().AddTextColumn("Name", "Name", sortable: true, editable: true, configureEditor: static editor => editor.Bind(IVisualComponent.EnabledProperty, "Open"));

        _ = bound ? grid.BindEditable("CanEdit") : grid.SetEditable(false);

        _ = Assert.Throws<InvalidOperationException>(() => grid.Regions);
    }

    /// <summary>An editor's own Enabled comes back once a static Editable turns on again.</summary>
    [Fact]
    public void AnEditorKeepsItsOwnEnabledOnceTheGridEditsAgain()
    {
        DataGridComponent grid = new DataGridComponent().AddTextColumn("Name", "Name", sortable: true, editable: true).SetEditable(false);
        IVisualComponent editor = ((ITemplatedComponent)grid).Templates["edit:Name"];

        _ = grid.Regions;
        Assert.False(editor.Enabled);

        _ = grid.SetEditable(true).Regions;
        Assert.Null(editor.Enabled);
    }

    [Theory]
    [InlineData("reclosed-after-bind")]
    [InlineData("reclosed-after-optional-bind")]
    public async Task StaticEditableFalseAfterBindEditableClosesServerWriteGate(string gridId)
    {
        await using UITestApp app = UITestApp.Create<HeldUIStartup>();
        (IUIHost host, RuntimeResolution resolution) = await AttachAsync(app);
        HeldGridController controller = Assert.IsType<HeldGridController>(resolution.Runtime!.Controller);
        UIComponentId editor = EditorOf(resolution.ViewResolution.View, gridId);

        controller.CanEdit = true;

        _ = await WriteAsync(host, resolution, editor, "Forged");
        _ = await RaiseAsync(host, resolution, editor);

        Assert.Equal("Saved", controller.Rows[0].Name);
        Assert.Equal(0, controller.Edits);
    }

    [Fact]
    public async Task StaticEditableTrueAfterBindEditableRemovesGridBindingAndOpensServerWriteGate()
    {
        await using UITestApp app = UITestApp.Create<HeldUIStartup>();
        (IUIHost host, RuntimeResolution resolution) = await AttachAsync(app);
        HeldGridController controller = Assert.IsType<HeldGridController>(resolution.Runtime!.Controller);
        UIComponentId editor = EditorOf(resolution.ViewResolution.View, "reopened-after-bind");

        Assert.False(controller.CanEdit);

        _ = await WriteAsync(host, resolution, editor, "Reopened");
        _ = await RaiseAsync(host, resolution, editor);

        Assert.Equal("Reopened", controller.Rows[0].Name);
        Assert.Equal(1, controller.Edits);
    }

    /// <summary>The row as the page is sent it: kept to the grid's column, sort, search and edit paths, the secret no path names left out.</summary>
    [Fact]
    public async Task ARowCarriesWhatTheGridNamesAndNothingElse()
    {
        (_, WebRenderMetadata metadata) = await RenderedView.RenderRouteResultAsync<HeldWebStartup, HeldUIStartup>(RowsRoute, services: static services => _ = services.AddDataGrid());
        UIItemProjection projection = Assert.IsType<UIItemProjection>(Assert.Single(Assert.Single(metadata.ItemValues).Items).Projection);

        Assert.False(projection.IsWhole);
        Assert.True(projection.TryGetMember(nameof(HeldRow.Plan), out _));
        Assert.True(projection.TryGetMember(nameof(HeldRow.Note), out _));
        Assert.True(projection.TryGetMember(nameof(HeldRow.Name), out _));
        Assert.False(projection.TryGetMember(nameof(HeldRow.Secret), out _));
    }

    /// <summary>What a windowed grid's viewer may ask its source for: its filters' and search box's properties by the grid's operators, its sortable columns.</summary>
    [Fact]
    public void AGridOffersItsColumnsFiltersAndSortsAndNothingElse()
    {
        DataGridComponent grid = new DataGridComponent()
            .SetSearch(nameof(HeldRow.Note))
            .AddTextColumn("Name", nameof(HeldRow.Name), sortable: true, filterable: true)
            .AddNumberColumn("Plan", nameof(HeldRow.Plan), sortable: false, filterable: true);
        UIItemsQueryTerms terms = Assert.IsType<UIItemsQueryTerms>(grid.QueryTerms);

        Assert.True(terms.Allows(new UIItemFilterTerm(nameof(HeldRow.Name), UIComparisonOperator.LikeIgnoreCase, "a")));
        Assert.True(terms.Allows(new UIItemFilterTerm(nameof(HeldRow.Note), UIComparisonOperator.LikeIgnoreCase, "a")));
        Assert.True(terms.Allows(new UIItemFilterTerm(nameof(HeldRow.Plan), UIComparisonOperator.LessOrEqual, 3)));
        Assert.False(terms.Allows(new UIItemFilterTerm(nameof(HeldRow.Plan), UIComparisonOperator.LikeIgnoreCase, "3")));
        Assert.False(terms.Allows(new UIItemFilterTerm(nameof(HeldRow.Name), UIComparisonOperator.GreaterOrEqual, "a")));
        Assert.False(terms.Allows(new UIItemFilterTerm(nameof(HeldRow.Note), UIComparisonOperator.Equal, "a")));
        Assert.False(terms.Allows(new UIItemFilterTerm(nameof(HeldRow.Secret), UIComparisonOperator.Equal, "x")));
        Assert.False(terms.Allows(new UIItemFilterTerm(nameof(HeldRow.Name), UIComparisonOperator.Regex, ".*")));
        Assert.False(terms.AllowSearch);
        Assert.True(terms.Allows(new UIItemSortTerm(nameof(HeldRow.Name), UIItemsSortDirection.Ascending)));
        Assert.False(terms.Allows(new UIItemSortTerm(nameof(HeldRow.Plan), UIItemsSortDirection.Ascending)));

        UIItemsQueryTerms defaultTerms = Assert.IsType<UIItemsQueryTerms>(new DataGridComponent().AddTextColumn("Name", "Name", sortable: false).QueryTerms);

        Assert.True(defaultTerms.AllowSearch);
        Assert.Empty(defaultTerms.FilterProperties);
        Assert.Empty(defaultTerms.SortProperties);
    }

    private static UIComponentId EditorOf(CompiledView view, string gridId)
        => view.Graph.GetRequiredSlot(view.Graph.GetRequiredComponentId(gridId), UIComponentSlotKind.TemplateVariant, $"{UIDataGridColumn.EditTemplatePrefix}:{nameof(HeldRow.Name)}").RootComponentId;

    private static async Task<(IUIHost Host, RuntimeResolution Resolution)> AttachAsync(UITestApp app)
    {
        IUIHost host = app.Services.GetRequiredService<IUIHost>();
        UIViewResolution view = await host.ResolveViewAsync(
            new UINavigationRequest { Route = Route },
            new UserSessionInitData { ConnectionId = "held-page", ClientWindowId = "held-window" },
            cancellationToken: TestContext.Current.CancellationToken
        ).ConfigureAwait(false);
        RuntimeResolution resolution = await host.AttachRuntimeAsync(view, new UIInstance { Id = "held-page", WindowId = "held-window", Navigation = view.Navigation }, TestContext.Current.CancellationToken).ConfigureAwait(false);

        return (host, resolution);
    }

    private static Task<ServerChangeSet> WriteAsync(IUIHost host, RuntimeResolution resolution, UIComponentId editor, string value)
        => host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet { Updates = [new ClientValueUIUpdate { Address = new UIPropertyAddress(editor, IInputComponent.ValueProperty, ["one"]), Value = value }] },
            TestContext.Current.CancellationToken
        );

    private static Task<UICommandExecutionResult> RaiseAsync(IUIHost host, RuntimeResolution resolution, UIComponentId editor)
    {
        CompiledUIEvent cellEdit = resolution.ViewResolution.View.Events.All.Single(candidate => candidate.Address.ComponentId == editor && candidate.Address.EventName == DataGridEvents.CellEdit);

        return host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = cellEdit.Id, DynamicParameters = ["one"] }, TestContext.Current.CancellationToken);
    }

    private sealed class HeldUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.Route<HeldGridView, HeldGridController>(Route);
            _ = application.Route<HeldRowsView, HeldGridController>(RowsRoute);
        }
    }

    private sealed class HeldWebStartup : WebStartupBase<HeldUIStartup>;

    /// <summary>A grid of rows declared on it, naming a column, a sort path and a search path; the secret is named by none.</summary>
    private sealed class HeldRowsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.grid.held-rows";

        protected override IVisualComponent CreateContent()
            => new DataGridComponent()
                .AddColumn("Plan", new ContainerComponent(), nameof(HeldRow.Plan))
                .SetSearch(nameof(HeldRow.Note))
                .AddTextColumn("Name", nameof(HeldRow.Name), sortable: true)
                .SetItems([new HeldRow("one") { Name = "Ann", Plan = "named-plan", Note = "searched-note", Secret = "unshown-secret" }]);
    }
}
