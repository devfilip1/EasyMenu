using EasyMenu.Application.Abstractions;
using EasyMenu.Domain.Reservations;

namespace EasyMenu.Application.Reservations;

public sealed class RandomReservationCodeGenerator : IReservationCodeGenerator
{
    public string Generate() => ReservationCode.Generate();
}
