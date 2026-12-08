namespace EasyMenu.Application.Abstractions;

/// <summary>Generates reservation codes (RandomReservationCodeGenerator in production; replaceable in tests) (002 R4).</summary>
/// <remarks>Signature created by the test author (002 T027); implementation belongs to T028.</remarks>
public interface IReservationCodeGenerator
{
    string Generate();
}
