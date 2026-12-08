using EasyMenu.Domain.Common;
using EasyMenu.Domain.Reservations;
using FluentAssertions;

namespace EasyMenu.UnitTests.Domain.Reservations;

/// <summary>BrazilianPhone (002 research R8): only digits are stored, 10 or 11, not starting with 0.</summary>
public sealed class BrazilianPhoneTests
{
    [Theory]
    [InlineData("(11) 98765-4321", "11987654321")]
    [InlineData("11987654321", "11987654321")]
    [InlineData("1133334444", "1133334444")]
    [InlineData("(11) 3333-4444", "1133334444")]
    [InlineData(" 11 98765.4321 ", "11987654321")]
    [InlineData("99 9 8765-4321", "99987654321")]
    public void Valid_phones_are_normalized_to_digits(string input, string expected)
    {
        BrazilianPhone.Normalize(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("119876543")]          // 9 digits
    [InlineData("119876543210")]       // 12 digits
    [InlineData("11 9876a-4321")]      // letter
    [InlineData("+5511987654321")]     // country code
    [InlineData("+55 (11) 98765-4321")]
    [InlineData("01987654321")]        // starts with 0
    [InlineData("0987654321")]
    [InlineData("(11) 98765/4321")]    // character not allowed
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Invalid_phones_are_invalid_phone(string? input)
    {
        var act = () => BrazilianPhone.Normalize(input);

        act.Should().Throw<DomainException>().Which.Code.Should().Be("invalid_phone");
    }

    [Theory]
    [InlineData("11987654321", "4321")]
    [InlineData("1133334444", "4444")]
    public void Last4_returns_the_last_four_digits(string normalized, string expected)
    {
        BrazilianPhone.Last4(normalized).Should().Be(expected);
    }
}
