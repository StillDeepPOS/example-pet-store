using Avalonia.Controls;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>
/// Cancelling a reservation: the post's preview tells what is kept (non-refundable items paid) and what is given back; the
/// refund method (the reservation's offered first) and the reason are chosen here. Confirming redoes the preview for this
/// method and this reason: the amount sent is the one the post returns then.
/// </summary>
[RequiresPermission("sales.refund")]
public partial class ReservationCancelDialog : PosDialog
{
    private readonly ReservationCancel _cancel;
    private readonly IReadOnlyList<PaymentMethodInfo> _methods;
    private readonly Guid? _customer;
    private readonly bool _refunds;
    private readonly string _other;
    private string? _reason;

    private ReservationCancelDialog(PosContext context, ReservationCancel cancel, ReservationCancellationResponse preview,
        IReadOnlyList<PaymentMethodInfo> methods, Guid? customer) : base(context)
    {
        _cancel = cancel;
        _methods = methods;
        _customer = customer;
        _refunds = preview.Refund is { Cents: > 0 };
        _other = L("Autre", "Other");
        InitializeComponent();
        Reservation shown = preview.Reservation ?? new Reservation();
        Title = L("Annuler la réservation ", "Cancel reservation ") + shown.Number;
        PaidText.Text = L($"Total {Screen.Format.Money(shown.Total)}, payé {Screen.Format.Money(shown.Paid)}.",
            $"Total {Screen.Format.Money(shown.Total)}, paid {Screen.Format.Money(shown.Paid)}.");
        KeptText.Text = preview.KeptLines.Count == 0
            ? L("Rien n'est gardé : la réservation s'annule et ses articles reviennent en stock.",
                "Nothing is kept: the reservation is cancelled and its items go back to stock.")
            : L($"Le commerce garde {Screen.Format.Money(preview.Kept)} : ", $"The store keeps {Screen.Format.Money(preview.Kept)}: ")
                + string.Join(", ", preview.KeptLines.Select(l => l.DisplayName))
                + L(" (ne se rembourse pas). Les autres articles reviennent en stock.", " (not refundable). The other items go back to stock.");
        RefundText.Text = L("À rendre au client : ", "Refund due to the customer: ") + Screen.Format.Money(preview.Refund);

        MethodPanel.IsVisible = _refunds;
        MethodLabel.Text = L("Mode de remboursement", "Refund method");
        Method.ItemsSource = methods.Select(m => Lang.PaymentMethod(m.Code, m.DisplayName)).ToList();
        string paidWith = preview.Refunds.FirstOrDefault()?.MethodCode ?? string.Empty;
        int paid = methods.ToList().FindIndex(m => m.Code == paidWith);
        Method.SelectedIndex = paid >= 0 ? paid : methods.Count > 0 ? 0 : -1;

        ReasonLabel.Text = L("Raison", "Reason");
        OtherReason.PlaceholderText = L("Raison de l'annulation", "Reason for the cancellation");
        foreach (string reason in new[] { L("Client ne vient plus", "Customer no longer coming"), L("Article indisponible", "Item unavailable"), L("Erreur de caisse", "Register error"), _other })
        {
            Button button = new() { Content = reason, Classes = { "action" } };
            button.Click += (_, _) => ChooseReason(reason);
            Reasons.Children.Add(button);
        }
        SetFooter(L("Annuler la réservation", "Cancel the reservation"), PrepareAsync, L("Fermer", "Close"));
    }

    /// <summary>
    /// The post's preview for the chosen method and reason, ready to send through <see cref="ReservationCancel.CancelAsync"/>;
    /// null if the dialog is closed without cancelling.
    /// </summary>
    public static Task<ReservationCancellationResponse?> ShowAsync(PosContext context, ReservationCancel cancel,
        ReservationCancellationResponse preview, IReadOnlyList<PaymentMethodInfo> methods, Guid? customer)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(cancel);
        ArgumentNullException.ThrowIfNull(preview);
        ArgumentNullException.ThrowIfNull(methods);
        return context.ShowDialogAsync<ReservationCancellationResponse>(new ReservationCancelDialog(context, cancel, preview, methods, customer));
    }

    /// <summary>
    /// The register's notice on cancellation: « RV… annulée : rendre 12,00 $ en Comptant. », built from the refunds returned
    /// by the post (<c>ReservationCancellationResponse.refunds</c>) and the names of its payment methods.
    /// </summary>
    public static string Notice(ReservationCancellationResponse cancelled, string shownNumber, PostConfig config, ScreenFormat format, Lang lang)
    {
        ArgumentNullException.ThrowIfNull(cancelled);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(format);
        ArgumentNullException.ThrowIfNull(lang);
        string number = cancelled.Reservation is { Number.Length: > 0 } after ? after.Number : shownNumber;
        if (cancelled.Refund is not { Cents: > 0 })
        {
            return lang.L($"{number} annulée : rien à rendre.", $"{number} cancelled: nothing to give back.");
        }
        string refunds = string.Join(lang.L(" et ", " and "), cancelled.Refunds.Select(r =>
        {
            string method = config.PaymentMethods.FirstOrDefault(m => m.Code == r.MethodCode)?.DisplayName ?? "?";
            return lang.L($"{format.Money(r.Amount)} en {method}", $"{format.Money(r.Amount)} in {method}");
        }));
        return lang.L($"{number} annulée : rendre {refunds}.", $"{number} cancelled: give back {refunds}.");
    }

    /// <summary>The touched reason is marked; « Autre » opens the field to fill in.</summary>
    private void ChooseReason(string reason)
    {
        _reason = reason;
        foreach (Button button in Reasons.Children.OfType<Button>()) button.Classes.Set("selected", Equals(button.Content, reason));
        OtherReason.IsVisible = reason == _other;
        if (OtherReason.IsVisible) OtherReason.Focus();
    }

    private string Reason => _reason == _other ? (OtherReason.Text ?? string.Empty).Trim() : _reason ?? string.Empty;

    /// <summary>The post's preview for this method and this reason; an extension's question is asked in front of this dialog.</summary>
    private async Task PrepareAsync()
    {
        if (string.IsNullOrWhiteSpace(Reason))
        {
            if (_reason == _other) Fail(L("Tapez la raison.", "Type the reason."), OtherReason);
            else Fail(L("Touchez la raison de l'annulation.", "Tap the reason for the cancellation."));
            return;
        }
        string methodCode = string.Empty;
        if (_refunds)
        {
            if (Method.SelectedIndex < 0)
            {
                Fail(L("Choisissez le mode de remboursement.", "Choose the refund method."));
                return;
            }
            methodCode = _methods[Method.SelectedIndex].Code;
        }
        Func<Interaction, Task<string?>> outer = _cancel.Ask;
        _cancel.Ask = question => InteractionChoiceDialog.ShowAsync(Context, question, _customer);
        try
        {
            if (await _cancel.PreviewAsync(methodCode, Reason) is { } prepared) Close(prepared);
        }
        catch (Grpc.Core.RpcException ex)
        {
            Fail(Screen.Explain(ex));
        }
        finally
        {
            _cancel.Ask = outer;
        }
    }
}
