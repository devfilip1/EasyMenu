using EasyMenu.Domain.Common;

namespace EasyMenu.Domain.Reservations;

/// <summary>A bookable space of an establishment (002 data-model "Space").</summary>
public sealed class Space : ITenantOwned
{
    public const int NameMaxLength = 80;
    public const int DescriptionMaxLength = 500;
    public const int PhotoPathMaxLength = 300;
    public const int MinCapacity = 1;
    public const int MaxCapacity = 500;
    public const long MaxPriceCents = 10_000_000;

    private Space(Guid id, Guid establishmentId, string name, string? description, int capacity, long priceCents,
        bool isActive, short weekdaysMask, DateTimeOffset createdAt)
    {
        Id = id;
        EstablishmentId = establishmentId;
        Name = name;
        Description = description;
        Capacity = capacity;
        PriceCents = priceCents;
        IsActive = isActive;
        WeekdaysMask = weekdaysMask;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public Guid EstablishmentId { get; private set; }

    public string Name { get; private set; }

    public string? Description { get; private set; }

    /// <summary>Path relative to the image storage root, or null.</summary>
    public string? PhotoPath { get; private set; }

    public int Capacity { get; private set; }

    /// <summary>Price of the space for one date, in cents; zero means free.</summary>
    public long PriceCents { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>Whether the reservation asks for the guest names (party = reserver + guests). On by default.</summary>
    public bool GuestListEnabled { get; private set; } = true;

    /// <summary>Enabled weekdays, stored as a bitmask (<see cref="Reservations.Weekdays"/>).</summary>
    public IReadOnlySet<DayOfWeek> Weekdays => Reservations.Weekdays.FromMask(WeekdaysMask);

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Soft delete (002 R5): a deleted space keeps its reservations' history.</summary>
    public DateTimeOffset? DeletedAt { get; private set; }

    /// <summary>Persisted as <c>weekdays_mask</c>.</summary>
    private short WeekdaysMask { get; set; }

    public static Space Create(
        Guid establishmentId,
        string name,
        string? description,
        int capacity,
        long priceCents,
        bool isActive,
        IReadOnlyCollection<DayOfWeek> weekdays,
        DateTimeOffset now,
        bool guestListEnabled = true) =>
        new(Guid.CreateVersion7(), establishmentId, ValidName(name), ValidDescription(description), ValidCapacity(capacity),
            ValidPrice(priceCents), isActive, ValidWeekdays(weekdays), now) { GuestListEnabled = guestListEnabled };

    /// <summary>Replaces every editable field, re-applying all invariants.</summary>
    public void Update(
        string name,
        string? description,
        int capacity,
        long priceCents,
        bool isActive,
        IReadOnlyCollection<DayOfWeek> weekdays,
        bool guestListEnabled = true)
    {
        // Validate everything before changing anything.
        var validName = ValidName(name);
        var validDescription = ValidDescription(description);
        var validCapacity = ValidCapacity(capacity);
        var validPrice = ValidPrice(priceCents);
        var validWeekdays = ValidWeekdays(weekdays);

        Name = validName;
        Description = validDescription;
        Capacity = validCapacity;
        PriceCents = validPrice;
        IsActive = isActive;
        WeekdaysMask = validWeekdays;
        GuestListEnabled = guestListEnabled;
    }

    /// <summary><c>IsActive</c>, not deleted, and <paramref name="date"/>'s weekday enabled.</summary>
    public bool AcceptsReservationsOn(DateOnly date) => IsBookable && Weekdays.Contains(date.DayOfWeek);

    /// <summary>Active and not deleted.</summary>
    public bool IsBookable => IsActive && DeletedAt is null;

    /// <summary>Soft delete (002 R5).</summary>
    public void Delete(DateTimeOffset now) => DeletedAt ??= now;

    public void SetPhoto(string photoPath) =>
        PhotoPath = !string.IsNullOrWhiteSpace(photoPath) && photoPath.Length <= PhotoPathMaxLength
            ? photoPath
            : throw new DomainException("validation_failed");

    public void RemovePhoto() => PhotoPath = null;

    private static string ValidName(string name)
    {
        var trimmed = (name ?? string.Empty).Trim();
        return trimmed.Length is >= 1 and <= NameMaxLength ? trimmed : throw new DomainException("validation_failed");
    }

    private static string? ValidDescription(string? description)
    {
        var trimmed = description?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        return trimmed.Length <= DescriptionMaxLength ? trimmed : throw new DomainException("validation_failed");
    }

    private static int ValidCapacity(int capacity) =>
        capacity is >= MinCapacity and <= MaxCapacity ? capacity : throw new DomainException("invalid_capacity");

    private static long ValidPrice(long priceCents) =>
        priceCents is >= 0 and <= MaxPriceCents ? priceCents : throw new DomainException("invalid_space_price");

    private static short ValidWeekdays(IReadOnlyCollection<DayOfWeek> weekdays) =>
        weekdays.Count > 0 ? Reservations.Weekdays.ToMask(weekdays) : throw new DomainException("invalid_weekdays");
}
