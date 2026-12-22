using Google.Protobuf.Collections;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Screen;

/// <summary>
/// Cancellation of a reservation through the contract: the preview (<c>SalesService.PreviewReservationCancellation</c>) tells
/// what the store keeps, what is given back and by which methods, then the cancellation (<c>CancelReservation</c>) is sent at
/// the amount shown, under a key kept for its retries. An extension's question goes through <see cref="Ask"/> and the
/// request is sent again with the answer. No computation here: amounts and kept lines come from the post.
/// </summary>
public sealed class ReservationCancel
{
    private readonly PostScreen _screen;
    private readonly CancelReservationRequest _request;

    /// <param name="transactionId">The reservation (<c>Reservation.transaction_id</c>).</param>
    public ReservationCancel(PostScreen screen, string transactionId)
    {
        ArgumentNullException.ThrowIfNull(screen);
        ArgumentException.ThrowIfNullOrWhiteSpace(transactionId);
        _screen = screen;
        _request = new CancelReservationRequest { TransactionId = transactionId };
    }

    /// <summary>Answers an extension's question; null = the screen gives up, nothing is done.</summary>
    public Func<Interaction, Task<string?>> Ask { get; set; } = static _ => Task.FromResult<string?>(null);

    /// <summary>Last preview returned by the post; null before the first one.</summary>
    public ReservationCancellationResponse? Preview { get; private set; }

    /// <summary>The cancellation's key, the same for every retry of this gesture.</summary>
    public string IdempotencyKey { get; } = Guid.NewGuid().ToString("D");

    /// <summary>
    /// Preview for this refund method (its code; empty = the method of the first payment) and this reason (empty allowed);
    /// nothing is recorded. Null when the screen gives up on a question.
    /// </summary>
    public async Task<ReservationCancellationResponse?> PreviewAsync(string refundMethodCode, string reason)
    {
        _request.RefundMethodCode = refundMethodCode ?? string.Empty;
        _request.Reason = reason ?? string.Empty;
        ReservationCancellationResponse? preview = await AnsweredAsync(_request.Answers,
            () => _screen.Client.Sales.PreviewReservationCancellationAsync(_request).ResponseAsync).ConfigureAwait(true);
        if (preview is not null)
        {
            Preview = preview;
        }
        return preview;
    }

    /// <summary>
    /// Cancels as the last preview showed it (<c>expected_refund</c>); the post refuses what changed in the meantime
    /// (<c>reservation_changed</c>). Null when the screen gives up on a question.
    /// </summary>
    /// <exception cref="InvalidOperationException">No preview was returned.</exception>
    public async Task<ReservationCancellationResponse?> CancelAsync()
    {
        if (Preview is not { } shown)
        {
            throw new InvalidOperationException("Apercu de l'annulation absent.");
        }
        CancelReservationRequest request = _request.Clone();
        request.ExpectedRefund = shown.Refund ?? new Money();
        request.IdempotencyKey = IdempotencyKey;
        return await AnsweredAsync(request.Answers,
            () => _screen.Client.Sales.CancelReservationAsync(request).ResponseAsync).ConfigureAwait(true);
    }

    /// <summary>Call replayed while an extension asks a question; each answer is added to <paramref name="answers"/>, which the call reads.</summary>
    private async Task<ReservationCancellationResponse?> AnsweredAsync(MapField<string, string> answers, Func<Task<ReservationCancellationResponse>> call)
    {
        while (true)
        {
            ReservationCancellationResponse response = await call().ConfigureAwait(true);
            if (response.Question is not { } asked)
            {
                return response;
            }
            string? value = await Ask(asked).ConfigureAwait(true);
            if (value is null)
            {
                return null;
            }
            answers[asked.Code] = value;
        }
    }
}
