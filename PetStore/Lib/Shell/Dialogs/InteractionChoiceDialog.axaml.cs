using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;
using StillDeep.Shared.Access;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>
/// An extension's question, returned by the contract (<c>CartResponse.question</c>, <c>Cart.pending_interactions</c>) or
/// asked by the screen itself (the sale's animal): choose among the proposals, search further
/// (<c>DocumentService.ListDocuments</c>), create a record or skip when the question allows it.
/// </summary>
[SignedInPage]
public partial class InteractionChoiceDialog : PosDialog
{
    /// <summary>Records offered by a search.</summary>
    private const int SearchLimit = 50;

    private readonly Interaction _question;
    private readonly Guid? _customer;
    private int _searched;

    /// <summary>Answer: the chosen id (empty for « Passer ») and the label of the proposal or of the record created.</summary>
    public sealed record ChoiceAnswer(string Value, string? Label);

    /// <summary>Every call this dialog makes to the POS core (InteractionChoiceDialog.Core.cs).</summary>
    private readonly InteractionChoiceCore _core;

    /// <param name="customer">Customer of the sale or of the line: owner of an animal created here.</param>
    private InteractionChoiceDialog(PosContext context, Interaction question, Guid? customer) : base(context)
    {
        _core = new InteractionChoiceCore(context.Screen);
        _question = question;
        _customer = customer;
        InitializeComponent();
        Title = question.Title;
        QuestionTitle.Text = question.Title;
        QuestionMessage.Text = question.Message;
        QuestionMessage.IsVisible = !string.IsNullOrWhiteSpace(question.Message);
        SearchPanel.IsVisible = question.SearchDocumentType.Length > 0;
        SearchLabel.Text = L("Chercher parmi toutes les fiches", "Search all records");
        CreateButton.Content = L("Nouvel animal", "New pet");
        CreateButton.IsVisible = question.CreateDocumentType == PetsExtension.Pet && Screen.Can(PetsExtension.Permissions.EditPets);
        SkipButton.Content = L("Passer", "Skip");
        SkipButton.IsVisible = !question.Required;
        CancelButton.Content = L("Annuler", "Cancel");
        ChooseButton.Content = L("Choisir", "Choose");
        ShowChoices(question.Choices);
        // Nothing to choose yet: search first.
        if (SearchPanel.IsVisible && question.Choices.Count == 0) FirstField = Search;
    }

    /// <summary>Answer to give back to the post with the gesture; null if the dialog is closed without answering.</summary>
    public static async Task<string?> ShowAsync(PosContext context, Interaction question, Guid? customer)
        => (await AskAsync(context, question, customer))?.Value;

    /// <summary>Answer and label chosen; null if the dialog is closed without answering.</summary>
    public static Task<ChoiceAnswer?> AskAsync(PosContext context, Interaction question, Guid? customer)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(question);
        return context.ShowDialogAsync<ChoiceAnswer>(new InteractionChoiceDialog(context, question, customer));
    }

    private void ShowChoices(IEnumerable<InteractionChoice> choices)
    {
        List<InteractionChoice> list = [.. choices];
        Choices.ItemsSource = list;
        Choices.SelectedIndex = list.Count > 0 ? 0 : -1;
    }

    /// <summary>Records of the type the question accepts; a more recent keystroke replaces the late answer.</summary>
    private async void OnSearchChanged(object? sender, TextChangedEventArgs e)
    {
        int searched = ++_searched;
        string text = (Search.Text ?? string.Empty).Trim();
        if (text.Length < 2)
        {
            ShowChoices(_question.Choices);
            return;
        }
        ErrorText.IsVisible = false;
        ListDocumentsResponse found;
        try
        {
            found = await _core.SearchDocumentsAsync(_question.SearchDocumentType, text, SearchLimit);
        }
        catch (RpcException ex)
        {
            ErrorText.Text = Screen.Explain(ex);
            ErrorText.IsVisible = true;
            return;
        }
        if (searched != _searched) return;
        ShowChoices(found.Documents.Select(d => new InteractionChoice { Value = d.DocumentId, Label = d.Label }));
    }

    private void OnChoose(object? sender, RoutedEventArgs e)
    {
        if (Choices.SelectedItem is InteractionChoice choice) Close(new ChoiceAnswer(choice.Value, choice.Label));
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e) => OnChoose(sender, e);

    private void OnSkip(object? sender, RoutedEventArgs e) => Close(new ChoiceAnswer(string.Empty, null));

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();

    /// <summary>An animal always has an owner: without a customer on the sale or the line, one is chosen first.</summary>
    private async void OnCreate(object? sender, RoutedEventArgs e)
    {
        CreateButton.IsEnabled = false;
        try
        {
            Guid? species = JsonNode.Parse(string.IsNullOrWhiteSpace(_question.CreatePrefillJson) ? "{}" : _question.CreatePrefillJson)?["species"] is JsonValue s
                && s.TryGetValue(out string? speciesText) && ContractIds.TryGuid(speciesText, out Guid id) ? id : null;
            if (await PetSheets.CreateAsync(Context, _customer, species) is { } created) Close(new ChoiceAnswer(created.Value, created.Label));
        }
        finally
        {
            CreateButton.IsEnabled = true;
        }
    }
}
