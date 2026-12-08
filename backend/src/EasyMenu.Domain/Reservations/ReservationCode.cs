namespace EasyMenu.Domain.Reservations;

/// <summary>6-character reservation code, same alphabet as the pickup code (002 R4).</summary>
/// <remarks>Stub created by the test author (002 T008) so the tests compile; implementation belongs to T009.</remarks>
public static class ReservationCode
{
    public const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";

    public const int Length = 6;

    public static string Generate() => throw new NotImplementedException();
}
