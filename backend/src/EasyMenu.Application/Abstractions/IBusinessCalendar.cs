namespace EasyMenu.Application.Abstractions;

/// <summary>"Today" and the reservation window in the establishment's time zone (002 research R1).</summary>
public interface IBusinessCalendar
{
    /// <summary>Current calendar date in <c>Reservations:TimeZone</c>.</summary>
    DateOnly Today { get; }

    /// <summary><see cref="Today"/> + <c>Reservations:MaxDaysAhead</c>.</summary>
    DateOnly MaxReservationDate { get; }

    /// <summary>True when <paramref name="date"/> is in [<see cref="Today"/>, <see cref="MaxReservationDate"/>].</summary>
    bool IsWithinWindow(DateOnly date);
}
