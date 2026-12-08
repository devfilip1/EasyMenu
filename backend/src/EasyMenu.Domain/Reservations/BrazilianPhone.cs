namespace EasyMenu.Domain.Reservations;

/// <summary>Brazilian phone with area code: 10 or 11 digits, not starting with 0 (002 R8).</summary>
/// <remarks>Stub created by the test author (002 T008) so the tests compile; implementation belongs to T009.</remarks>
public static class BrazilianPhone
{
    /// <summary>Keeps only the digits; accepts digits, spaces, <c>( ) - .</c>; anything else or a bad length gives <c>invalid_phone</c>.</summary>
    public static string Normalize(string? input) => throw new NotImplementedException();

    /// <summary>Last 4 digits of a normalized phone (shown to the consumer as <c>•••• 4321</c>).</summary>
    public static string Last4(string normalized) => throw new NotImplementedException();
}
