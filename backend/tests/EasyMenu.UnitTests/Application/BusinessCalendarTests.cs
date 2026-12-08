using EasyMenu.Application.Common;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace EasyMenu.UnitTests.Application;

/// <summary>"Today" and the reservation window in America/Sao_Paulo (002 research R1).</summary>
public sealed class BusinessCalendarTests
{
    private static BusinessCalendar Calendar(DateTimeOffset utcNow, string timeZone = "America/Sao_Paulo", int maxDaysAhead = 60) =>
        new(new FakeTimeProvider(utcNow), Options.Create(new ReservationOptions { TimeZone = timeZone, MaxDaysAhead = maxDaysAhead }));

    private static DateTimeOffset Utc(string iso) => DateTimeOffset.Parse(iso, System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    public void One_minute_before_midnight_in_sao_paulo_is_still_the_previous_day()
    {
        Calendar(Utc("2026-12-09T02:59:00Z")).Today.Should().Be(new DateOnly(2026, 12, 8));
    }

    [Fact]
    public void Midnight_in_sao_paulo_is_the_next_day()
    {
        Calendar(Utc("2026-12-09T03:00:00Z")).Today.Should().Be(new DateOnly(2026, 12, 9));
    }

    [Fact]
    public void Today_follows_the_time_provider()
    {
        var clock = new FakeTimeProvider(Utc("2026-12-09T02:59:00Z"));
        var calendar = new BusinessCalendar(clock, Options.Create(new ReservationOptions()));
        calendar.Today.Should().Be(new DateOnly(2026, 12, 8));

        clock.Advance(TimeSpan.FromMinutes(1));

        calendar.Today.Should().Be(new DateOnly(2026, 12, 9), "the calendar reads the clock on every call");
    }

    [Fact]
    public void Max_reservation_date_is_today_plus_max_days_ahead()
    {
        var calendar = Calendar(Utc("2026-12-09T15:00:00Z"));

        calendar.MaxReservationDate.Should().Be(new DateOnly(2026, 12, 9).AddDays(60));
    }

    [Fact]
    public void Max_days_ahead_comes_from_the_options()
    {
        Calendar(Utc("2026-12-09T15:00:00Z"), maxDaysAhead: 30).MaxReservationDate.Should().Be(new DateOnly(2027, 1, 8));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(60, true)]
    [InlineData(-1, false)]
    [InlineData(61, false)]
    public void Window_is_inclusive_at_both_ends(int daysFromToday, bool expected)
    {
        var calendar = Calendar(Utc("2026-12-09T15:00:00Z"));

        calendar.IsWithinWindow(calendar.Today.AddDays(daysFromToday)).Should().Be(expected);
    }

    [Fact]
    public void Window_uses_the_sao_paulo_date_near_midnight()
    {
        // 02:59Z on the 9th is still the 8th in São Paulo: the 8th is inside, the 7th is not.
        var calendar = Calendar(Utc("2026-12-09T02:59:00Z"));

        calendar.IsWithinWindow(new DateOnly(2026, 12, 8)).Should().BeTrue();
        calendar.IsWithinWindow(new DateOnly(2026, 12, 7)).Should().BeFalse();
    }

    [Fact]
    public void Defaults_are_sao_paulo_and_sixty_days()
    {
        var options = new ReservationOptions();

        options.TimeZone.Should().Be("America/Sao_Paulo");
        options.MaxDaysAhead.Should().Be(60);
        ReservationOptions.SectionName.Should().Be("Reservations");
    }

    [Fact]
    public void Invalid_time_zone_fails_at_construction_with_a_clear_message()
    {
        var act = () => Calendar(Utc("2026-12-09T15:00:00Z"), timeZone: "Mars/Olympus_Mons");

        var exception = act.Should().Throw<Exception>().Which;

        exception.Should().NotBeOfType<NotImplementedException>("the constructor must validate the time zone");
        exception.Message.Should().Contain("Mars/Olympus_Mons").And.Contain("Reservations:TimeZone");
    }
}
