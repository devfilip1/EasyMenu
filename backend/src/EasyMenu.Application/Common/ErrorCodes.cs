namespace EasyMenu.Application.Common;

/// <summary>Stable values of the ProblemDetails <c>code</c> extension (contract ErrorCode).</summary>
public static class ErrorCodes
{
    public const string ValidationFailed = "validation_failed";
    public const string InvalidCredentials = "invalid_credentials";
    public const string EmailTaken = "email_taken";
    public const string SlugTaken = "slug_taken";
    public const string NotFound = "not_found";
    public const string Unauthorized = "unauthorized";
    public const string Forbidden = "forbidden";
    public const string PickupCodeRequired = "pickup_code_required";
    public const string InvalidPickupCode = "invalid_pickup_code";
    public const string OrderAlreadyPickedUp = "order_already_picked_up";

    // Feature 002: space reservations.
    public const string InvalidCapacity = "invalid_capacity";
    public const string InvalidWeekdays = "invalid_weekdays";
    public const string InvalidSpacePrice = "invalid_space_price";
    public const string SpaceHasFutureReservations = "space_has_future_reservations";
    public const string SpaceUnavailable = "space_unavailable";
    public const string DateNotAvailable = "date_not_available";
    public const string InvalidReservationDate = "invalid_reservation_date";
    public const string PartySizeExceedsCapacity = "party_size_exceeds_capacity";
    public const string InvalidPhone = "invalid_phone";
    public const string SpaceAlreadyReserved = "space_already_reserved";
    public const string ReservationNotFound = "reservation_not_found";
    public const string ReservationAlreadyCancelled = "reservation_already_cancelled";
    public const string CancellationReasonRequired = "cancellation_reason_required";
}
