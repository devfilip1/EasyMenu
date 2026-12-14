using System.ComponentModel.DataAnnotations;
using EasyMenu.Domain.Reservations;

namespace EasyMenu.Application.Reservations;

// Request/response shapes of contracts/openapi.yaml for the owner agenda (002 FR-020..FR-023a):
// CancelReservationRequest, AdminReservation and AdminReservationPage.

public sealed class CancelReservationRequest
{
    /// <summary>
    /// Required in the body; an empty or blank value is a domain error (<c>cancellation_reason_required</c>),
    /// checked after the reservation is found and known to be confirmed.
    /// </summary>
    [Required(AllowEmptyStrings = true)]
    [StringLength(Reservation.CancellationReasonMaxLength)]
    public required string Reason { get; init; }
}

public sealed class AdminReservationResponse
{
    public required Guid Id { get; init; }

    public required string Code { get; init; }

    public required ReservationStatus Status { get; init; }

    public required DateOnly Date { get; init; }

    public required Guid SpaceId { get; init; }

    /// <summary>Space name snapshot taken at confirmation.</summary>
    public required string SpaceName { get; init; }

    /// <summary>Null when the space does not ask for people.</summary>
    public required int? PartySize { get; init; }

    public required IReadOnlyList<string> Guests { get; init; }

    public required string CustomerName { get; init; }

    /// <summary>Digits only; visible to the owner alone (FR-010b).</summary>
    public required string CustomerPhone { get; init; }

    public required long PriceCents { get; init; }

    public long? RefundedCents { get; init; }

    public string? CancellationReason { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset? CancelledAt { get; init; }
}

public sealed class AdminReservationPageResponse
{
    public required IReadOnlyList<AdminReservationResponse> Items { get; init; }

    public required int Page { get; init; }

    public required int PageSize { get; init; }

    public required int TotalCount { get; init; }
}
