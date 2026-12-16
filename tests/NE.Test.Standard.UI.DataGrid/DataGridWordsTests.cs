using System.Reflection;
using NE.Standard.UI.DataGrid;
using NE.Standard.UI.Web.DataGrid;
using Xunit;

namespace NE.Test.Standard.UI.DataGrid;

/// <summary>Every word the grid's own controls carry (<see cref="UIDataGridWords"/>) has its English in the web package's table.</summary>
public sealed class DataGridWordsTests
{
    [Fact]
    public void EveryKeyTheGridWritesIsOneTheWebPackageTranslates()
    {
        DataGridStrings strings = new();
        FieldInfo[] keys = typeof(UIDataGridWords).GetFields(BindingFlags.Public | BindingFlags.Static);

        Assert.NotEmpty(keys);

        foreach (FieldInfo key in keys)
            Assert.True(strings.English.ContainsKey((string)key.GetRawConstantValue()!), $"{key.Name} has no English in DataGridStrings.");
    }
}
