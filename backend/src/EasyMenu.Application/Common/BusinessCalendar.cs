using EasyMenu.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace EasyMenu.Application.Common;

/// <summary><see cref="IBusinessCalendar"/> over <see cref="TimeProvider"/> and the configured time zone.</summary>
/// <remarks>Stub created by the test author (002 T006) so the tests compile; implementation belongs to T007.</remarks>
public sealed class BusinessCalendar : IBusinessCalendar
{
    /// <summary>Resolves the configured time zone; an unknown id fails here with a clear message.</summary>
    public BusinessCalendar(TimeProvider timeProvider, IOptions<ReservationOptions> options) =>
        throw new NotImplementedException();

    public DateOnly Today => throw new NotImplementedException();

    public DateOnly MaxReservationDate => throw new NotImplementedException();

    public bool IsWithinWindow(DateOnly date) => throw new NotImplementedException();
}
