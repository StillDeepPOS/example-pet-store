using Avalonia.Controls;
using StillDeep.Examples.PetStore.Screen;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>
/// What the post gives each of its screens and dialogs: its language, the contract (<see cref="Screen"/>)
/// through which everything goes, and the post's sale on that contract (<see cref="Cart"/>). The post window
/// (<see cref="Shell"/>) registers here when it opens.
/// </summary>
public sealed class PosContext(Lang lang, PostScreen screen, SaleCart cart)
{
    public Lang Lang { get; } = lang;

    /// <summary>Contract client on the post's direct link, refusal texts and formatting in the post's language.</summary>
    public PostScreen Screen { get; } = screen;

    /// <summary>The post's sale: the sale and checkout show it, the window and the assistant add to it.</summary>
    public SaleCart Cart { get; } = cart;

    /// <summary>The post's name, tabs and colours.</summary>
    public PostDesign Design { get; init; } = PostDesign.Register;

    /// <summary>Post window: tabs, notices, a customer's record, invoice.</summary>
    public MainShell? Shell { get; set; }

    /// <summary>Opens a dialog over the post window and waits for its answer (<see cref="MainShell.ShowDialogAsync{T}"/>).</summary>
    public Task<T?> ShowDialogAsync<T>(Window dialog)
        => Shell is { } shell ? shell.ShowDialogAsync<T>(dialog) : throw new InvalidOperationException("La fenêtre du poste n'est pas encore ouverte.");
}
