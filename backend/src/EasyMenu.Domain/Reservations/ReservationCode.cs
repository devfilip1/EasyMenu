using System.Security.Cryptography;

namespace EasyMenu.Domain.Reservations;

/// <summary>6-character reservation code, same alphabet as the pickup code (002 R4).</summary>
public static class ReservationCode
{
    public const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";
    public const int Length = 6;

    /// <summary>Random code from <see cref="Alphabet"/> (cryptographic RNG).</summary>
    public static string Generate() => RandomNumberGenerator.GetString(Alphabet, Length);
}
