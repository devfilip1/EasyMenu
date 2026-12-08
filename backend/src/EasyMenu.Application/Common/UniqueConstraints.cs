namespace EasyMenu.Application.Common;

/// <summary>
/// Unique indexes that protect business rules against races, and the error code each one means (FR-002, FR-003).
/// The names follow the snake_case naming convention of the EF Core model.
/// </summary>
public static class UniqueConstraints
{
    public const string UserNormalizedEmail = "ix_users_normalized_email";
    public const string EstablishmentSlug = "ix_establishments_slug";

    /// <summary>One confirmed reservation per space and date (002): a lost race is 409 space_already_reserved.</summary>
    public const string ReservationSpaceDateConfirmed = "ux_reservations_space_date_confirmed";

    /// <summary>Reservation code per establishment: not mapped, a collision is retried with a new code.</summary>
    public const string ReservationEstablishmentCode = "ux_reservations_establishment_code";

    /// <summary>Reservation public token: not mapped, a collision is retried with a new token.</summary>
    public const string ReservationPublicToken = "ux_reservations_public_token";

    /// <summary>The error code of a violated constraint, or null when it has no business meaning (a bug: 500).</summary>
    public static string? ErrorCodeFor(string constraintName) => constraintName switch
    {
        UserNormalizedEmail => ErrorCodes.EmailTaken,
        EstablishmentSlug => ErrorCodes.SlugTaken,
        ReservationSpaceDateConfirmed => ErrorCodes.SpaceAlreadyReserved,
        _ => null,
    };
}
