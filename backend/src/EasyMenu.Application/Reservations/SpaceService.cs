using EasyMenu.Application.Abstractions;
using EasyMenu.Application.Common;
using EasyMenu.Application.Menu;
using EasyMenu.Domain.Common;
using EasyMenu.Domain.Reservations;
using Microsoft.EntityFrameworkCore;

namespace EasyMenu.Application.Reservations;

/// <summary>
/// Owner's bookable spaces (002 FR-001..FR-005). Queries are filtered by the DbContext: tenant and soft delete,
/// so a removed space or one of another establishment is not found.
/// </summary>
public sealed class SpaceService(
    IAppDbContext db, ITenantContext tenant, IImageStorage imageStorage, IBusinessCalendar calendar, TimeProvider timeProvider)
{
    /// <summary>Ordered by name; includes inactive spaces, excludes removed ones.</summary>
    public async Task<IReadOnlyList<SpaceResponse>> ListAsync(CancellationToken cancellationToken) =>
        (await db.Spaces.AsNoTracking().OrderBy(s => s.Name).ThenBy(s => s.Id).ToListAsync(cancellationToken))
            .Select(ToResponse).ToList();

    public async Task<SpaceResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        ToResponse(await FindAsync(id, cancellationToken));

    public async Task<SpaceResponse> CreateAsync(SpaceRequest request, CancellationToken cancellationToken)
    {
        Validate(request);
        var space = Space.Create(tenant.RequireEstablishmentId(), request.Name, request.Description, request.Capacity,
            request.PriceCents, request.IsActive, request.Weekdays, timeProvider.GetUtcNowForStorage(), request.GuestListEnabled);

        db.Spaces.Add(space);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(space);
    }

    /// <summary>Replaces every field. Reservations keep their snapshots (FR-004).</summary>
    public async Task<SpaceResponse> UpdateAsync(Guid id, SpaceRequest request, CancellationToken cancellationToken)
    {
        var space = await FindAsync(id, cancellationToken);
        Validate(request);
        space.Update(request.Name, request.Description, request.Capacity, request.PriceCents, request.IsActive, request.Weekdays,
            request.GuestListEnabled);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(space);
    }

    /// <summary>Soft delete (R5), refused while a confirmed reservation is dated today or later.</summary>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var space = await FindAsync(id, cancellationToken);
        var today = calendar.Today;
        if (await db.Reservations.AnyAsync(
                r => r.SpaceId == id && r.Status == ReservationStatus.Confirmed && r.ReservationDate >= today, cancellationToken))
        {
            throw new ConflictException(ErrorCodes.SpaceHasFutureReservations);
        }

        space.Delete(timeProvider.GetUtcNowForStorage());
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Saves (or replaces) the photo; a failed upload leaves the space and its current photo untouched.</summary>
    public async Task<SpaceResponse> SetPhotoAsync(Guid id, Stream content, long length, CancellationToken cancellationToken)
    {
        var space = await FindAsync(id, cancellationToken);
        var previousPath = space.PhotoPath;
        var newPath = await imageStorage.SaveValidatedAsync(space.EstablishmentId, content, length, cancellationToken);
        try
        {
            space.SetPhoto(newPath);
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            imageStorage.Delete(newPath);
            throw;
        }

        imageStorage.DeleteIfAny(previousPath);
        return ToResponse(space);
    }

    public async Task DeletePhotoAsync(Guid id, CancellationToken cancellationToken)
    {
        var space = await FindAsync(id, cancellationToken);
        var previousPath = space.PhotoPath;
        space.RemovePhoto();
        await db.SaveChangesAsync(cancellationToken);
        imageStorage.DeleteIfAny(previousPath);
    }

    /// <summary>Photo URL relative to the API root, or null (default image).</summary>
    public static string? PhotoUrlOf(Space space) =>
        space.PhotoPath is null ? null : MenuItemService.MediaPathPrefix + space.PhotoPath;

    public static SpaceResponse ToResponse(Space space) => new()
    {
        Id = space.Id,
        Name = space.Name,
        Description = space.Description,
        PhotoUrl = PhotoUrlOf(space),
        Capacity = space.Capacity,
        PriceCents = space.PriceCents,
        IsActive = space.IsActive,
        GuestListEnabled = space.GuestListEnabled,
        Weekdays = space.Weekdays.Order().ToList(),
    };

    // Rules the DataAnnotations cannot express; keyed by field like the model validation errors.
    private static void Validate(SpaceRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            errors["name"] = ["The name must not be blank."];
        }

        if (request.Weekdays.Distinct().Count() != request.Weekdays.Count)
        {
            errors["weekdays"] = ["The weekdays must not repeat."];
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }

    private async Task<Space> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Spaces.SingleOrDefaultAsync(s => s.Id == id, cancellationToken) ?? throw new NotFoundException();
}
