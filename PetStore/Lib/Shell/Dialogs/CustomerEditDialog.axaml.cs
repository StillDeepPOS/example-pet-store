using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>
/// Creating or editing a customer file. The dialog returns what was typed (<see cref="MemberForm"/>);
/// <see cref="MemberRequests"/> turns it into the request to the post, which validates. A creation picks up what was
/// searched without result: a phone, an email or a name.
/// </summary>
[RequiresPermission("member.update")]
public partial class CustomerEditDialog : PosDialog
{
    private CustomerEditDialog(PosContext context, Member? existing, string? searched) : base(context)
    {
        InitializeComponent();
        Title = existing is null ? L("Nouveau client", "New customer") : L("Modifier le client", "Edit the customer");
        FirstLabel.Text = L("Prénom", "First name");
        LastLabel.Text = L("Nom", "Last name");
        PhoneLabel.Text = L("Téléphone", "Phone");
        EmailLabel.Text = L("Courriel", "Email");
        AddressLabel.Text = L("Adresse", "Address");
        CityLabel.Text = L("Ville", "City");
        PostalLabel.Text = L("Code postal", "Postal code");
        NotesLabel.Text = L("Note", "Note");
        if (existing is not null)
        {
            FirstName.Text = existing.FirstName;
            LastName.Text = existing.LastName;
            Phone.Text = existing.Phone;
            Email.Text = existing.Email;
            Notes.Text = existing.Notes;
            if (MemberRequests.PrimaryAddress(existing) is { } address)
            {
                Line1.Text = address.Line1;
                City.Text = address.City;
                PostalCode.Text = address.PostalCode;
            }
        }
        else
        {
            Prefill(searched);
        }
        FirstField = FirstName;
        SetFooter(L("Enregistrer", "Save"), SaveAsync);
    }

    /// <summary>What was typed; null if the dialog is closed without saving.</summary>
    public static Task<MemberForm?> ShowAsync(PosContext context, Member? existing, string? searched = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.ShowDialogAsync<MemberForm>(new CustomerEditDialog(context, existing, searched));
    }

    /// <summary>The searched text becomes the field it looks like: an @ = email, 7 digits or more = phone, otherwise the name.</summary>
    private void Prefill(string? searched)
    {
        string text = (searched ?? string.Empty).Trim();
        if (text.Length == 0) return;
        if (text.Contains('@', StringComparison.Ordinal))
        {
            Email.Text = text;
        }
        else if (text.Count(char.IsAsciiDigit) >= 7)
        {
            Phone.Text = text;
        }
        else
        {
            string[] words = text.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            FirstName.Text = words[0];
            LastName.Text = words.Length > 1 ? words[1] : string.Empty;
        }
    }

    private Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(FirstName.Text) && string.IsNullOrWhiteSpace(LastName.Text))
        {
            Fail(L("Entrez au moins un nom.", "Enter at least one name."), FirstName);
            return Task.CompletedTask;
        }
        Close(new MemberForm(Text(FirstName.Text), Text(LastName.Text), Text(Phone.Text), Text(Email.Text),
            Text(Line1.Text), Text(City.Text), Text(PostalCode.Text), Text(Notes.Text)));
        return Task.CompletedTask;
    }

    private static string Text(string? value) => value ?? string.Empty;
}
