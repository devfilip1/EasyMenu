namespace EasyMenu.Application.Common;

/// <summary>Configuration section <c>Reservations</c> (002 research R1).</summary>
public sealed class ReservationOptions
{
    public const string SectionName = "Reservations";

    /// <summary>IANA time zone id used to compute "today".</summary>
    public string TimeZone { get; set; } = "America/Sao_Paulo";

    /// <summary>How many days ahead (inclusive) a reservation may be made.</summary>
    public int MaxDaysAhead { get; set; } = 60;
}
