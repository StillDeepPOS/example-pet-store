using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>
/// Name, date and description of a customer-file document, at the lengths the post allows (<c>CustomerFileLimits</c>).
/// Returns the change to send (<c>CustomerFileService.ChangeFile</c>); null if the dialog is closed without saving.
/// </summary>
[RequiresPermission("member.update")]
public partial class FileEditDialog : PosDialog
{
    /// <summary>The post's bounds before its first list: those the server announces (200 and 1000 characters).</summary>
    private const int DefaultNameLength = 200;
    private const int DefaultDescriptionLength = 1000;

    private readonly CustomerFile _file;

    private FileEditDialog(PosContext context, CustomerFile file, CustomerFileLimits? limits) : base(context)
    {
        _file = file;
        InitializeComponent();
        Title = file.FileName;
        NameLabel.Text = L("Nom", "Name");
        DateLabel.Text = L("Date", "Date");
        DescriptionLabel.Text = L("Description", "Description");
        FileName.MaxLength = limits is { MaxNameLength: > 0 } ? limits.MaxNameLength : DefaultNameLength;
        Description.MaxLength = limits is { MaxDescriptionLength: > 0 } ? limits.MaxDescriptionLength : DefaultDescriptionLength;
        FileName.Text = file.Name;
        Day.SelectedDate = CustomerFiles.DayOf(file.Date)?.ToDateTime(TimeOnly.MinValue);
        Description.Text = file.Description;
        FirstField = FileName;
        SetFooter(L("Enregistrer", "Save"), SaveAsync);
    }

    public static Task<CustomerFileChangeRequest?> ShowAsync(PosContext context, CustomerFile file, CustomerFileLimits? limits)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(file);
        return context.ShowDialogAsync<CustomerFileChangeRequest>(new FileEditDialog(context, file, limits));
    }

    private Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(FileName.Text))
        {
            Fail(L("Le nom est requis.", "The name is required."), FileName);
        }
        else if (Day.SelectedDate is not { } day)
        {
            Fail(L("Choisissez une date.", "Choose a date."));
        }
        else
        {
            // Date only, kept at midnight UTC as the contract describes it.
            Close(new CustomerFileChangeRequest
            {
                FileId = _file.FileId,
                Name = FileName.Text.Trim(),
                Date = CustomerFiles.DateOf(DateOnly.FromDateTime(day)),
                Description = Description.Text ?? string.Empty,
            });
        }
        return Task.CompletedTask;
    }
}
