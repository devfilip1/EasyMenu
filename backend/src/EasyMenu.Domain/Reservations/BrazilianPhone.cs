using EasyMenu.Domain.Common;

namespace EasyMenu.Domain.Reservations;

/// <summary>Brazilian phone with area code: 10 or 11 digits, not starting with 0 (002 R8).</summary>
public static class BrazilianPhone
{
    public const string InvalidPhone = "invalid_phone";
    public const int MaxLength = 11;

    /// <summary>Keeps only the digits; accepts digits, spaces, <c>( ) - .</c>; anything else or a bad length gives <c>invalid_phone</c>.</summary>
    public static string Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input) || input.Any(c => !char.IsAsciiDigit(c) && c is not (' ' or '(' or ')' or '-' or '.')))
        {
            throw new DomainException(InvalidPhone);
        }

        var digits = new string(input.Where(char.IsAsciiDigit).ToArray());
        return digits.Length is 10 or MaxLength && digits[0] != '0'
            ? digits
            : throw new DomainException(InvalidPhone);
    }

    /// <summary>Last 4 digits of a normalized phone (shown to the consumer as <c>•••• 4321</c>).</summary>
    public static string Last4(string normalized) => normalized[^4..];
}
