using System.ComponentModel.DataAnnotations;
using EasyMenu.Application.Menu;
using EasyMenu.Domain.Establishments;
using EasyMenu.Domain.Reservations;

namespace EasyMenu.Application.Reservations;

// Contract shapes PlaceReservationRequest / PublicReservation. Only these fields are read: prices or totals sent
// by the client are ignored, and the full phone never leaves the server (FR-010b).

public sealed class PlaceReservationRequest
{
    public required Guid SpaceId { get; init; }

    public required DateOnly Date { get; init; }

    /// <summary>Guest names without the reserver (party = 1 + guests); each one is checked by the domain.</summary>
    [MaxLength(Space.MaxCapacity - 1)]
    public IReadOnlyList<string> Guests { get; init; } = [];

    /// <summary>Blank or longer than 60 characters is 400 validation_failed (the domain trims it).</summary>
    [Required]
    [StringLength(Reservation.CustomerNameMaxLength)]
    public required string CustomerName { get; init; }

    /// <summary>Brazilian phone with area code; the format is checked before the slug (002 R16).</summary>
    [Required]
    [StringLength(30)]
    public required string CustomerPhone { get; init; }
}

public sealed class PublicReservationResponse
{
    public required string PublicToken { get; init; }

    public required string Code { get; init; }

    public required ReservationStatus Status { get; init; }

    public required DateOnly Date { get; init; }

    /// <summary>Null when the space does not ask for people.</summary>
    public required int? PartySize { get; init; }

    public required IReadOnlyList<string> Guests { get; init; }

    public required string CustomerName { get; init; }

    /// <summary>Only the last 4 digits (FR-010b).</summary>
    public required string CustomerPhoneLast4 { get; init; }

    /// <summary>Snapshot of the space name at confirmation.</summary>
    public required string SpaceName { get; init; }

    /// <summary>Snapshot of the amount paid.</summary>
    public required long PriceCents { get; init; }

    public long? RefundedCents { get; init; }

    public string? CancellationReason { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset? CancelledAt { get; init; }

    public required PublicEstablishmentResponse Establishment { get; init; }
}

public static class ReservationMappings
{
    public static PublicReservationResponse ToPublicReservation(Reservation reservation, Establishment establishment) => new()
    {
        PublicToken = reservation.PublicToken,
        Code = reservation.Code,
        Status = reservation.Status,
        Date = reservation.ReservationDate,
        PartySize = reservation.PartySize,
        Guests = reservation.Guests,
        CustomerName = reservation.CustomerName,
        CustomerPhoneLast4 = BrazilianPhone.Last4(reservation.CustomerPhone),
        SpaceName = reservation.SpaceNameSnapshot,
        PriceCents = reservation.PriceCents,
        RefundedCents = reservation.RefundedCents,
        CancellationReason = reservation.CancellationReason,
        CreatedAt = reservation.CreatedAt,
        CancelledAt = reservation.CancelledAt,
        Establishment = new PublicEstablishmentResponse { Name = establishment.Name, Slug = establishment.Slug },
    };
}
