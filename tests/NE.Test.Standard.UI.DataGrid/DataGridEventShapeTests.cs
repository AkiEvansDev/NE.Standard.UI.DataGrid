using System.Collections.Generic;
using System.Linq;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.DataGrid;
using NE.Standard.UI.Primitives.Interaction;
using Xunit;

namespace NE.Test.Standard.UI.DataGrid;

/// <summary>
/// A grid's events take bound and literal arguments as the core's do; a cell's edit still names its row and its column, the given
/// arguments after them, on an editor added before the command and one added after it alike.
/// </summary>
public sealed class DataGridEventShapeTests
{
    private static readonly KeyValuePair<string, object?> Sheet = new("sheet", "orders");

    [Fact]
    public void AQueryAndASelectionChangeTakeLiteralArguments()
    {
        DataGridComponent grid = new DataGridComponent("orders").OnQueryChangeLiteral("Reload", Sheet).OnSelectionChangeLiteral("Choose", Sheet);

        foreach (var eventName in new[] { DataGridEvents.QueryChange, DataGridEvents.SelectionChange })
        {
            UIEvent registered = Assert.Single(grid.Events, candidate => candidate.Name == eventName);

            Assert.Equal(UIActionArgumentKind.Literal, registered.Action.Arguments["sheet"].Kind);
            Assert.Equal("orders", registered.Action.Arguments["sheet"].Value);
        }
    }

    [Fact]
    public void ACellEditKeepsItsRowAndColumnBeforeTheGivenArguments()
    {
        DataGridComponent grid = new DataGridComponent("orders")
            .AddTextColumn("Name", "Name", sortable: true, editable: true)
            .OnCellEditLiteral("Saved", Sheet)
            .AddTextColumn("Note", "Note", sortable: true, editable: true);

        foreach (UIDataGridColumn column in grid.Columns.Cast<UIDataGridColumn>())
        {
            IVisualComponent editor = ((ITemplatedComponent)grid).Templates[column.EditTemplateKey];
            UIEvent edit = Assert.Single(editor.Events, candidate => candidate.Name == DataGridEvents.CellEdit);

            Assert.Equal(["column", "id", "sheet"], [.. edit.Action.Arguments.Keys.Order(System.StringComparer.Ordinal)]);
            Assert.Equal(column.Key, edit.Action.Arguments["column"].Value);
            Assert.Equal("orders", edit.Action.Arguments["sheet"].Value);
        }
    }
}
