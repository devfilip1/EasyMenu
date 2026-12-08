using System.Text.RegularExpressions;
using EasyMenu.Domain.Reservations;
using FluentAssertions;

namespace EasyMenu.UnitTests.Domain.Reservations;

/// <summary>ReservationCode.Generate (002 research R4).</summary>
public sealed partial class ReservationCodeTests
{
    private const int Samples = 10_000;

    [GeneratedRegex("^[2-9A-HJKMNP-Z]{6}$")]
    private static partial Regex Format();

    [Fact]
    public void Generated_codes_always_match_the_format()
    {
        for (var i = 0; i < Samples; i++)
        {
            ReservationCode.Generate().Should().MatchRegex(Format(), "sample {0}", i);
        }
    }

    [Fact]
    public void Generated_codes_use_the_whole_alphabet()
    {
        var used = Enumerable.Range(0, Samples).SelectMany(_ => ReservationCode.Generate()).ToHashSet();

        used.Should().BeEquivalentTo(ReservationCode.Alphabet.ToHashSet());
    }

    [Fact]
    public void Generated_codes_are_varied()
    {
        Enumerable.Range(0, 1_000).Select(_ => ReservationCode.Generate()).Distinct().Count()
            .Should().BeGreaterThan(990, "31^6 ≈ 887 million combinations");
    }

    [Fact]
    public void Alphabet_and_length_match_the_contract()
    {
        ReservationCode.Alphabet.Should().Be("23456789ABCDEFGHJKMNPQRSTUVWXYZ");
        ReservationCode.Length.Should().Be(6);
    }
}
