namespace EasyMenu.Domain.Reservations;

/// <summary>Weekday set ↔ <c>weekdays_mask</c> bitmask (bit = <c>1 &lt;&lt; (int)DayOfWeek</c>, Sunday = bit 0) (002 R2).</summary>
public static class Weekdays
{
    /// <summary>Every day of the week: 127.</summary>
    public const short AllDaysMask = 0b111_1111;

    public static short ToMask(IEnumerable<DayOfWeek> days) =>
        (short)days.Aggregate(0, (mask, day) => mask | (1 << (int)day));

    public static IReadOnlySet<DayOfWeek> FromMask(short mask) =>
        Enum.GetValues<DayOfWeek>().Where(day => (mask & (1 << (int)day)) != 0).ToHashSet();
}
