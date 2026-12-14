using EasyMenu.Domain.Common;

namespace EasyMenu.Domain.Reservations;

/// <summary>A confirmed (paid) reservation of a space for one date (002 data-model "Reservation").</summary>
public sealed class Reservation : ITenantOwned
{
    public const int CustomerNameMaxLength = 60;
    public const int CancellationReasonMaxLength = 200;

    private Reservation(Guid id, Guid establishmentId, Guid spaceId, string publicToken, string code, DateOnly reservationDate,
        int? partySize, List<string> guests, string customerName, string customerPhone, string spaceNameSnapshot, long priceCents,
        ReservationStatus status, string? paymentTransactionId, DateTimeOffset createdAt)
    {
        Id = id;
        EstablishmentId = establishmentId;
        SpaceId = spaceId;
        PublicToken = publicToken;
        Code = code;
        ReservationDate = reservationDate;
        PartySize = partySize;
        Guests = guests;
        CustomerName = customerName;
        CustomerPhone = customerPhone;
        SpaceNameSnapshot = spaceNameSnapshot;
        PriceCents = priceCents;
        Status = status;
        PaymentTransactionId = paymentTransactionId;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public Guid EstablishmentId { get; private set; }

    public Guid SpaceId { get; private set; }

    public string PublicToken { get; private set; }

    public string Code { get; private set; }

    public DateOnly ReservationDate { get; private set; }

    /// <summary>Reserver plus guests; null when the space does not ask for people (<see cref="Space.GuestListEnabled"/>).</summary>
    public int? PartySize { get; private set; }

    /// <summary>Guest names, trimmed, without the reserver; empty when the space does not ask for them.</summary>
    public List<string> Guests { get; private set; }

    public string CustomerName { get; private set; }

    /// <summary>Digits only, 10 or 11 (<see cref="BrazilianPhone"/>).</summary>
    public string CustomerPhone { get; private set; }

    /// <summary>Name of the space at confirmation (FR-013).</summary>
    public string SpaceNameSnapshot { get; private set; }

    /// <summary>Price of the space at confirmation, in cents (snapshot).</summary>
    public long PriceCents { get; private set; }

    public ReservationStatus Status { get; private set; }

    /// <summary>Null for a free space (nothing is charged).</summary>
    public string? PaymentTransactionId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public string? CancellationReason { get; private set; }

    /// <summary><see cref="PriceCents"/> when a paid reservation is cancelled; null otherwise (FR-023a).</summary>
    public long? RefundedCents { get; private set; }

    /// <summary>
    /// Validates in this order: space_unavailable → invalid_reservation_date → date_not_available →
    /// party_size_exceeds_capacity (reserver + guests) → guest names → customer name / invalid_phone; snapshots the
    /// space name and price. A space without guest list takes no guests and keeps no party size.
    /// </summary>
    public static Reservation Confirm(
        Space space,
        DateOnly date,
        DateOnly today,
        DateOnly maxDate,
        IReadOnlyList<string> guests,
        string customerName,
        string phone,
        string code,
        string publicToken,
        string? paymentTransactionId,
        DateTimeOffset now)
    {
        if (!space.IsBookable)
        {
            throw new DomainException("space_unavailable");
        }

        if (date < today || date > maxDate)
        {
            throw new DomainException("invalid_reservation_date");
        }

        if (!space.AcceptsReservationsOn(date))
        {
            throw new DomainException("date_not_available");
        }

        int? partySize = null;
        if (space.GuestListEnabled)
        {
            partySize = 1 + guests.Count;
            if (partySize > space.Capacity)
            {
                throw new DomainException("party_size_exceeds_capacity");
            }
        }
        else if (guests.Count > 0)
        {
            throw new DomainException("validation_failed");
        }

        var validGuests = guests.Select(ValidPersonName).ToList();

        var validName = ValidCustomerName(customerName);
        var normalizedPhone = BrazilianPhone.Normalize(phone);

        return new Reservation(Guid.CreateVersion7(), space.EstablishmentId, space.Id, publicToken, code, date, partySize,
            validGuests, validName, normalizedPhone, space.Name, space.PriceCents, ReservationStatus.Confirmed, paymentTransactionId, now);
    }

    /// <summary>Records the charge of a paid reservation (the reservation id is the payment reference, 002 R7).</summary>
    public void RecordPayment(string transactionId) => PaymentTransactionId = transactionId;

    /// <summary>A new code/token after a uniqueness collision, before the reservation is saved.</summary>
    public void ReassignIdentifiers(string code, string publicToken)
    {
        Code = code;
        PublicToken = publicToken;
    }

    /// <summary>confirmed → cancelled; blank reason gives cancellation_reason_required, twice gives reservation_already_cancelled.</summary>
    public void Cancel(string? reason, DateTimeOffset now)
    {
        if (Status == ReservationStatus.Cancelled)
        {
            throw new DomainException("reservation_already_cancelled");
        }

        var trimmed = reason?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            throw new DomainException("cancellation_reason_required");
        }

        if (trimmed.Length > CancellationReasonMaxLength)
        {
            throw new DomainException("validation_failed");
        }

        Status = ReservationStatus.Cancelled;
        CancelledAt = now;
        CancellationReason = trimmed;
        RefundedCents = PriceCents > 0 ? PriceCents : null;
    }

    private static string ValidCustomerName(string customerName) => ValidPersonName(customerName);

    private static string ValidPersonName(string name)
    {
        var trimmed = (name ?? string.Empty).Trim();
        return trimmed.Length is >= 1 and <= CustomerNameMaxLength ? trimmed : throw new DomainException("validation_failed");
    }
}
