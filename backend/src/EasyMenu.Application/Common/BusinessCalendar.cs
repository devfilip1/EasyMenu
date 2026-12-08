using EasyMenu.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace EasyMenu.Application.Common;

/// <summary>
/// <see cref="IBusinessCalendar"/> over <see cref="TimeProvider"/> and the configured time zone (002 research R1).
/// The clock is read on every call, so "today" turns at midnight of <c>Reservations:TimeZone</c>.
/// </summary>
public sealed class BusinessCalendar : IBusinessCalendar
{
    private readonly TimeProvider _timeProvider;
    private readonly TimeZoneInfo _timeZone;
    private readonly int _maxDaysAhead;

    /// <summary>Resolves the configured time zone; an unknown id fails here with a clear message.</summary>
    public BusinessCalendar(TimeProvider timeProvider, IOptions<ReservationOptions> options)
    {
        _timeProvider = timeProvider;
        _timeZone = ResolveTimeZone(options.Value.TimeZone);
        _maxDaysAhead = options.Value.MaxDaysAhead;
    }

    public DateOnly Today =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_timeProvider.GetUtcNow(), _timeZone).DateTime);

    public DateOnly MaxReservationDate => Today.AddDays(_maxDaysAhead);

    public bool IsWithinWindow(DateOnly date)
    {
        var today = Today;
        return date >= today && date <= today.AddDays(_maxDaysAhead);
    }

    private static TimeZoneInfo ResolveTimeZone(string id)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (Exception exception) when (exception is TimeZoneNotFoundException or InvalidTimeZoneException or ArgumentException)
        {
            throw new InvalidOperationException(
                $"Unknown time zone '{id}' in {ReservationOptions.SectionName}:{nameof(ReservationOptions.TimeZone)}. " +
                "Use an IANA id such as America/Sao_Paulo.", exception);
        }
    }
}
