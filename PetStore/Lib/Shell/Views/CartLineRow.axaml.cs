using Avalonia.Controls;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>Visual of a cart line; the sale screen fills its named parts and listens to its buttons.</summary>
public partial class CartLineRow : UserControl
{
    public CartLineRow()
    {
        InitializeComponent();
    }

    /// <summary>The cart line shown here (<c>CartLine.line_id</c>).</summary>
    public string LineId { get; init; } = string.Empty;

    public void Select(bool selected) => Row.Classes.Set("selected", selected);

    /// <summary>The line that just arrived or changed lights up for a moment.</summary>
    public void Flash()
    {
        Row.Classes.Add("flash");
        Avalonia.Threading.DispatcherTimer.RunOnce(() => Row.Classes.Remove("flash"), TimeSpan.FromMilliseconds(900));
        this.BringIntoView();
    }
}
