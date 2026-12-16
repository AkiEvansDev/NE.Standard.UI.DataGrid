using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.DataGrid;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Testing;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.DataGrid;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.DataGrid;

/// <summary>
/// Cross-host <c>DragKind</c> and <c>OnDrop</c> on <see cref="DataGridComponent"/>: a drag-source grid with <c>DragHandle</c> draws its
/// row grips without needing <c>Draggable</c>, marks checkbox and detail-chevron cells <c>data-ui-no-row-drag</c>, and receives a
/// <see cref="UIDrop"/> command between grids.
/// </summary>
public sealed partial class DataGridDragDropTests
{
    private const string Route = "/grid-drag-drop";

    [Fact]
    public async Task ADragSourceGridRendersItsKindEffectsGripsAndNoRowDragCells()
    {
        var html = await RenderedView.RenderRouteAsync<DragGridWebStartup, DragGridUIStartup>(Route, services: static services => _ = services.AddDataGrid());
        var backlogStart = html.IndexOf($"{WebAttributes.Name}=\"backlog\"", StringComparison.Ordinal);
        var sprintStart = html.IndexOf($"{WebAttributes.Name}=\"sprint\"", StringComparison.Ordinal);

        Assert.True(backlogStart >= 0 && sprintStart > backlogStart);

        var backlogHtml = html[backlogStart..sprintStart];
        var backlogRoot = RenderedView.FirstTag(html[html.LastIndexOf('<', backlogStart, StringComparison.Ordinal)..]);

        Assert.Contains($"{WebAttributes.DragKind}=\"task\"", backlogRoot, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.DragEffects}=\"move copy\"", backlogRoot, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.DragSource}=\"backlog\"", backlogRoot, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.RowsDragHandle, backlogRoot, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.RowsDraggable, backlogRoot, StringComparison.Ordinal);
        Assert.Contains("ui-row__grip", backlogHtml, StringComparison.Ordinal);

        var sprintHtml = html[sprintStart..];
        var detailCell = TagContaining(sprintHtml, "ui-data-grid__cell--detail");
        var selectCell = TagContaining(sprintHtml, "ui-table__cell--select");

        Assert.Contains(WebAttributes.NoRowDrag, detailCell, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.NoRowDrag, selectCell, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADropBetweenDataGridsExecutesTheTargetGridsOnDropCommand()
    {
        await using UITestApp app = UITestApp.Create<DragGridUIStartup>(services => _ = services.AddTransient(_ => new DragGridController()));
        IUIHost host = app.Services.GetRequiredService<IUIHost>();
        UIViewResolution view = await host.ResolveViewAsync(
            new UINavigationRequest { Route = Route },
            new UserSessionInitData { ConnectionId = "c-1", ClientWindowId = "tab-1", Credential = "anon" },
            cancellationToken: TestContext.Current.CancellationToken
        );
        RuntimeResolution runtime = await host.AttachRuntimeAsync(view, "tab-1", TestContext.Current.CancellationToken);
        DragGridController controller = Assert.IsType<DragGridController>(runtime.Runtime!.Controller);
        CompiledUIEvent dropEvent = Assert.Single(runtime.CompiledView.Events.All, static candidate => candidate.Address.EventName == EventNames.DropPrefix + "task");

        UICommandExecutionResult result = await host.ProcessEventAsync(
            runtime.Handle,
            new UICommandRequest
            {
                EventId = dropEvent.Id,
                DynamicParameters = [/*lang=json,strict*/ """{"kind":"task","source":"backlog","keys":["t-1"],"index":1,"folder":null,"effect":"move"}"""]
            },
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Command.Success);
        Assert.Equal(["t-2"], [.. controller.Backlog.Select(static row => row.Id)]);
        Assert.Equal(["s-1", "t-1"], [.. controller.Sprint.Select(static row => row.Id)]);
    }

    private static string TagContaining(string html, string marker)
    {
        var index = html.IndexOf(marker, StringComparison.Ordinal);

        Assert.True(index >= 0, $"Expected '{marker}' in rendered HTML.");

        return RenderedView.FirstTag(html[html.LastIndexOf('<', index, StringComparison.Ordinal)..]);
    }

    internal sealed class TaskRow(string id, string title) : RecursiveObservable, IBindableItem
    {
        public string Id { get; } = id;

        public string Title { get; } = title;
    }

    internal sealed partial class DragGridController : UIControllerBase
    {
        [RecursiveMember(false)]
        public RecursiveCollection<TaskRow> Backlog { get; } =
        [
            new("t-1", "Spec"),
            new("t-2", "Ship")
        ];

        [RecursiveMember(false)]
        public RecursiveCollection<TaskRow> Sprint { get; } =
        [
            new("s-1", "Verify")
        ];

        [UICommand]
        public void DropIntoSprint(UIDrop drop)
        {
            List<TaskRow> moved = [];

            for (var i = 0; i < drop.Keys.Count; i++)
            {
                var key = drop.Keys[i];

                for (var j = 0; j < Backlog.Count; j++)
                {
                    if (string.Equals(Backlog[j].Id, key, StringComparison.Ordinal))
                    {
                        moved.Add(Backlog[j]);

                        if (drop.Effect == UIDropEffect.Move)
                            Backlog.RemoveAt(j);

                        break;
                    }
                }
            }

            var insertAt = Math.Clamp(drop.Index ?? Sprint.Count, 0, Sprint.Count);

            for (var i = 0; i < moved.Count; i++)
                Sprint.Insert(insertAt + i, moved[i]);
        }
    }

    internal sealed class DragGridView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.datagrid.drag-drop";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new DataGridComponent("backlog")
                    .SetAccessibleName("Backlog")
                    .SetItems([new TaskRow("t-1", "Spec"), new TaskRow("t-2", "Ship")])
                    .SetDragKind("task")
                    .SetDragEffects(UIDragEffects.All)
                    .SetDragHandle(true)
                    .SetDragHandlePlacement(UIDragHandlePlacement.Start)
                    .AddTextColumn<TaskRow>("Title", static x => x.Title, sortable: false, content: true)
                )
                .AddChild(new DataGridComponent("sprint")
                    .SetAccessibleName("Sprint")
                    .SetItems([new TaskRow("s-1", "Verify")])
                    .SetSelectionMode(UISelectionMode.Many)
                    .AddDetailColumn()
                    .AddTextColumn<TaskRow>("Title", static x => x.Title, sortable: false, editable: true, content: true)
                    .SetDetailTemplate(new ContainerComponent())
                    .OnDrop("task", nameof(DragGridController.DropIntoSprint))
                );
    }

    internal sealed class DragGridUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder app)
            => _ = app.Route<DragGridView, DragGridController>(Route);
    }

    internal sealed class DragGridWebStartup : WebStartupBase<DragGridUIStartup>;
}
