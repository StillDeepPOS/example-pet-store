using Avalonia.Controls;
using Avalonia.Interactivity;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>The post's startup window: the wait and its step, then a refusal and its Close button (which quits the application).</summary>
public partial class StartWindow : Window
{
    private readonly Lang _lang;

    public StartWindow(Lang lang, PostDesign design)
    {
        ArgumentNullException.ThrowIfNull(lang);
        ArgumentNullException.ThrowIfNull(design);
        _lang = lang;
        InitializeComponent();
        Title = design.Title(lang);
        Heading.Text = design.LogoSaysName ? Title : design.StoreName ?? "StillDeep Pet Store";
        Station.Text = Title;
        Station.IsVisible = !design.LogoSaysName;
        Message.Text = lang.L("Démarrage du poste…", "Starting the register…");
        CloseButton.Content = lang.L("Fermer", "Close");
    }

    /// <summary>The step the post is at, under the wait: its text and, when it can be counted, how far it is.</summary>
    public void Show(StartupStep step)
    {
        ArgumentNullException.ThrowIfNull(step);
        Step.Text = step.Text;
        Progress.IsIndeterminate = step.Percent is null;
        Progress.Value = step.Percent ?? 0;
    }

    /// <summary>The post will not open: the title names the cause, the text says what to do.</summary>
    public void Refuse(string title, string message)
    {
        Progress.IsVisible = false;
        Step.IsVisible = false;
        Heading.Text = title;
        Message.Text = message;
        // Class by class: a local colour (even null) would take precedence over the « danger » style and leave the text invisible.
        Message.Classes.Remove("muted");
        Message.Classes.Add("danger");
        CloseButton.IsVisible = true;
        CloseButton.Focus();
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close();
}
