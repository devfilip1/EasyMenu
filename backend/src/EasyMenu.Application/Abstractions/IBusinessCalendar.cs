namespace EasyMenu.Application.Abstractions;

/// <summary>"Today" and the reservation window in the establishment's time zone (002 research R1).</summary>
/// <remarks>Signature created by the test author (002 T006); implementation belongs to T007.</remarks>
public interface IBusinessCalendar
{
    /// <summary>Current calendar date in <c>Reservations:TimeZone</c>.</summary>
    DateOnly Today { get; }

    /// <summary><see cref="Today"/> + <c>Reservations:MaxDaysAhead</c>.</summary>
    DateOnly MaxReservationDate { get; }

    /// <summary>True when <paramref name="date"/> is in [<see cref="Today"/>, <see cref="MaxReservationDate"/>].</summary>
    bool IsWithinWindow(DateOnly date);
}
