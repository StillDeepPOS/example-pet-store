using StillDeep.Examples.PetStore.Shell.Views;
using StillDeep.Shared.Access;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>
/// Choosing a customer: the Customers screen in choice mode (<see cref="CustomersView"/>). A double-click or the button
/// (label given by the caller) returns the customer; a customer created here is also the chosen customer. The window waits
/// for keyboard scanner reads (<see cref="IScanWindow"/>): a member card scanned here opens its file.
/// </summary>
[RequiresPermission("member.search")]
public partial class CustomerPickerDialog : PosDialog, IScanWindow
{
    private CustomerPickerDialog(PosContext context, string? pickLabel, string? title) : base(context)
    {
        InitializeComponent();
        Title = title ?? L("Client", "Customer");
        CustomersView customers = new(context, pickLabel ?? L("Choisir ce client", "Choose this customer"), PickedAsync);
        Host.Content = customers;
        Opened += async (_, _) => await customers.ShownAsync();
        Closed += (_, _) => customers.Dispose();
    }

    /// <summary>Chosen customer; null if the dialog is closed without choosing. <paramref name="title"/>: the question asked as title.</summary>
    public static Task<CustomerChoice?> ShowAsync(PosContext context, string? pickLabel = null, string? title = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.ShowDialogAsync<CustomerChoice>(new CustomerPickerDialog(context, pickLabel, title));
    }

    private Task PickedAsync(CustomerChoice customer)
    {
        Close(customer);
        return Task.CompletedTask;
    }
}
