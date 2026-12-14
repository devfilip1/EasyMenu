using EasyMenu.Application.Abstractions;
using EasyMenu.Application.Common;
using EasyMenu.Application.Menu;
using EasyMenu.Domain.Establishments;
using EasyMenu.Domain.Reservations;
using Microsoft.EntityFrameworkCore;

namespace EasyMenu.Application.Reservations;

// Contract shapes PublicSpaceList / PublicSpace / SpaceAvailability: no isActive, deletedAt or establishmentId.

public sealed class PublicSpaceListResponse
{
    public required PublicEstablishmentResponse Establishment { get; init; }

    /// <summary>Today in the establishment's time zone (002 R1).</summary>
    public required DateOnly Today { get; init; }

    /// <summary>Last bookable date (today + MaxDaysAhead).</summary>
    public required DateOnly MaxDate { get; init; }

    public required IReadOnlyList<PublicSpaceResponse> Spaces { get; init; }
}

public sealed class PublicSpaceResponse
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    public string? Description { get; init; }

    public string? PhotoUrl { get; init; }

    public required int Capacity { get; init; }

    public required long PriceCents { get; init; }

    public required bool GuestListEnabled { get; init; }

    public required IReadOnlyList<DayOfWeek> Weekdays { get; init; }
}

public sealed class SpaceAvailabilityResponse
{
    public required Guid SpaceId { get; init; }

    public required DateOnly From { get; init; }

    public required DateOnly To { get; init; }

    /// <summary>Ascending dates of the window on enabled weekdays without a confirmed reservation.</summary>
    public required IReadOnlyList<DateOnly> AvailableDates { get; init; }
}

/// <summary>
/// Anonymous spaces and availability by slug (FR-006..FR-009). There is no tenant: the filters are bypassed
/// explicitly, every query is scoped to the slug's establishment and repeats <c>DeletedAt == null</c>.
/// </summary>
public sealed class PublicSpaceService(IAppDbContext db, IBusinessCalendar calendar)
{
    public async Task<PublicSpaceListResponse> ListAsync(string slug, CancellationToken cancellationToken)
    {
        var establishment = await FindEstablishmentAsync(slug, cancellationToken);
        var spaces = await BookableSpaces(establishment.Id).OrderBy(s => s.Name).ToListAsync(cancellationToken);

        return new PublicSpaceListResponse
        {
            Establishment = new PublicEstablishmentResponse { Name = establishment.Name, Slug = establishment.Slug },
            Today = calendar.Today,
            MaxDate = calendar.MaxReservationDate,
            Spaces = spaces.Select(ToResponse).ToList(),
        };
    }

    public async Task<SpaceAvailabilityResponse> GetAvailabilityAsync(string slug, Guid spaceId, CancellationToken cancellationToken)
    {
        var establishment = await FindEstablishmentAsync(slug, cancellationToken);
        // Inactive, deleted, unknown or another establishment's space: not found.
        var space = await BookableSpaces(establishment.Id).SingleOrDefaultAsync(s => s.Id == spaceId, cancellationToken)
            ?? throw new NotFoundException();

        var from = calendar.Today;
        var to = calendar.MaxReservationDate;
        var reserved = (await db.Reservations.IgnoreQueryFilters().AsNoTracking()
                .Where(r => r.EstablishmentId == establishment.Id && r.SpaceId == spaceId
                    && r.Status == ReservationStatus.Confirmed && r.ReservationDate >= from && r.ReservationDate <= to)
                .Select(r => r.ReservationDate)
                .ToListAsync(cancellationToken))
            .ToHashSet();

        return new SpaceAvailabilityResponse
        {
            SpaceId = space.Id,
            From = from,
            To = to,
            AvailableDates = Enumerable.Range(0, to.DayNumber - from.DayNumber + 1)
                .Select(from.AddDays)
                .Where(date => space.AcceptsReservationsOn(date) && !reserved.Contains(date))
                .ToList(),
        };
    }

    private async Task<Establishment> FindEstablishmentAsync(string slug, CancellationToken cancellationToken) =>
        await db.Establishments.AsNoTracking().SingleOrDefaultAsync(e => e.Slug == slug, cancellationToken)
        ?? throw new NotFoundException(PublicMenuService.EstablishmentNotFound);

    private IQueryable<Space> BookableSpaces(Guid establishmentId) =>
        db.Spaces.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.EstablishmentId == establishmentId && s.DeletedAt == null && s.IsActive);

    private static PublicSpaceResponse ToResponse(Space space) => new()
    {
        Id = space.Id,
        Name = space.Name,
        Description = space.Description,
        PhotoUrl = space.PhotoPath is null ? null : MenuItemService.MediaPathPrefix + space.PhotoPath,
        Capacity = space.Capacity,
        PriceCents = space.PriceCents,
        GuestListEnabled = space.GuestListEnabled,
        Weekdays = space.Weekdays.Order().ToList(),
    };
}
