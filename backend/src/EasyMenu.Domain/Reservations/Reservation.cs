namespace EasyMenu.Domain.Reservations;

/// <summary>A confirmed (paid) reservation of a space for one date (002 data-model "Reservation").</summary>
/// <remarks>Stub created by the test author (002 T008) so the tests compile; implementation belongs to T009.</remarks>
public sealed class Reservation
{
    private Reservation()
    {
    }

    public Guid Id => throw new NotImplementedException();

    public Guid EstablishmentId => throw new NotImplementedException();

    public Guid SpaceId => throw new NotImplementedException();

    public string PublicToken => throw new NotImplementedException();

    public string Code => throw new NotImplementedException();

    public DateOnly ReservationDate => throw new NotImplementedException();

    public int PartySize => throw new NotImplementedException();

    public string CustomerName => throw new NotImplementedException();

    public string CustomerPhone => throw new NotImplementedException();

    public string SpaceNameSnapshot => throw new NotImplementedException();

    public long PriceCents => throw new NotImplementedException();

    public ReservationStatus Status => throw new NotImplementedException();

    public string? PaymentTransactionId => throw new NotImplementedException();

    public DateTimeOffset CreatedAt => throw new NotImplementedException();

    public DateTimeOffset? CancelledAt => throw new NotImplementedException();

    public string? CancellationReason => throw new NotImplementedException();

    public long? RefundedCents => throw new NotImplementedException();

    /// <summary>
    /// Validates in this order: space_unavailable → invalid_reservation_date → date_not_available →
    /// party_size_exceeds_capacity → customer name / invalid_phone; snapshots the space name and price.
    /// </summary>
    public static Reservation Confirm(
        Space space,
        DateOnly date,
        DateOnly today,
        DateOnly maxDate,
        int partySize,
        string customerName,
        string phone,
        string code,
        string publicToken,
        string? paymentTransactionId,
        DateTimeOffset now) => throw new NotImplementedException();

    /// <summary>confirmed → cancelled; blank reason gives cancellation_reason_required, twice gives reservation_already_cancelled.</summary>
    public void Cancel(string? reason, DateTimeOffset now) => throw new NotImplementedException();
}
