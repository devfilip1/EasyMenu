namespace EasyMenu.Domain.Reservations;

/// <summary>Weekday set ↔ <c>weekdays_mask</c> bitmask (bit = <c>1 &lt;&lt; (int)DayOfWeek</c>, Sunday = bit 0) (002 R2).</summary>
/// <remarks>Stub created by the test author (002 T008) so the tests compile; implementation belongs to T009.</remarks>
public static class Weekdays
{
    public static short ToMask(IEnumerable<DayOfWeek> days) => throw new NotImplementedException();

    public static IReadOnlySet<DayOfWeek> FromMask(short mask) => throw new NotImplementedException();
}
