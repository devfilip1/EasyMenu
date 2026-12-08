namespace EasyMenu.Domain.Reservations;

/// <summary>A bookable space of an establishment (002 data-model "Space").</summary>
/// <remarks>Stub created by the test author (002 T008) so the tests compile; implementation belongs to T009.</remarks>
public sealed class Space
{
    private Space()
    {
    }

    public Guid Id => throw new NotImplementedException();

    public Guid EstablishmentId => throw new NotImplementedException();

    public string Name => throw new NotImplementedException();

    public string? Description => throw new NotImplementedException();

    public string? PhotoPath => throw new NotImplementedException();

    public int Capacity => throw new NotImplementedException();

    public long PriceCents => throw new NotImplementedException();

    public bool IsActive => throw new NotImplementedException();

    public IReadOnlySet<DayOfWeek> Weekdays => throw new NotImplementedException();

    public DateTimeOffset CreatedAt => throw new NotImplementedException();

    public DateTimeOffset? DeletedAt => throw new NotImplementedException();

    public static Space Create(
        Guid establishmentId,
        string name,
        string? description,
        int capacity,
        long priceCents,
        bool isActive,
        IReadOnlyCollection<DayOfWeek> weekdays,
        DateTimeOffset now) => throw new NotImplementedException();

    /// <summary>Replaces every editable field, re-applying all invariants.</summary>
    public void Update(
        string name,
        string? description,
        int capacity,
        long priceCents,
        bool isActive,
        IReadOnlyCollection<DayOfWeek> weekdays) => throw new NotImplementedException();

    /// <summary><c>IsActive</c>, not deleted, and <paramref name="date"/>'s weekday enabled.</summary>
    public bool AcceptsReservationsOn(DateOnly date) => throw new NotImplementedException();

    /// <summary>Soft delete (002 R5).</summary>
    public void Delete(DateTimeOffset now) => throw new NotImplementedException();
}
