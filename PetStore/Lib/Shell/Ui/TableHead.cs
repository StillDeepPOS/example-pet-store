using System.Globalization;
using Avalonia.Controls;

namespace StillDeep.Examples.PetStore.Shell.Ui;

/// <summary>
/// A table's header (the theme's Border.table-head): the column titles, laid out like those of the rows of the
/// <c>ListBox.table</c> that follows. <c>Columns</c> takes the same syntax as <c>Grid.ColumnDefinitions</c>.
/// </summary>
public class TableHead : Border
{
    private readonly Grid _grid = new() { Classes = { "row" } };

    /// <summary>Styled like a Border: the theme's « Border.table-head » styles (margin, line, titles) apply to it.</summary>
    protected override Type StyleKeyOverride => typeof(Border);

    public TableHead()
    {
        Classes.Add("table-head");
        Child = _grid;
    }

    /// <summary>Column widths, for example « 2*,150,* »: the same as the table's row.</summary>
    public string Columns
    {
        get => _grid.ColumnDefinitions.ToString();
        set => _grid.ColumnDefinitions = new ColumnDefinitions(value);
    }

    /// <summary>
    /// Columns of amounts or quantities, for example « 1,3 »: their title is right-aligned like their cells (the theme's
    /// TextBlock.num).
    /// </summary>
    public string RightColumns { get; set; } = string.Empty;

    /// <summary>Column titles, from left to right, in the post's language.</summary>
    public void Titles(params string[] titles)
    {
        ArgumentNullException.ThrowIfNull(titles);
        _grid.Children.Clear();
        for (int column = 0; column < titles.Length; column++)
        {
            TextBlock title = new() { Text = titles[column] };
            if (RightColumns.Split(',', StringSplitOptions.TrimEntries).Contains(column.ToString(CultureInfo.InvariantCulture))) title.Classes.Add("num");
            Grid.SetColumn(title, column);
            _grid.Children.Add(title);
        }
    }
}
