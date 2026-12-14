using EasyMenu.Application.Abstractions;
using EasyMenu.Application.Common;
using EasyMenu.Domain.Reservations;
using Microsoft.EntityFrameworkCore;

namespace EasyMenu.Application.Reservations;

/// <summary>Owner agenda and cancellation (002 FR-020..FR-023a). Queries are tenant-filtered by the DbContext.</summary>
public sealed class ReservationAdminService(IAppDbContext db, IBusinessCalendar calendar, TimeProvider timeProvider)
{
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 200;

    /// <summary>
    /// Ordered by date, then creation. Without <paramref name="from"/> the agenda starts today (establishment
    /// calendar); <paramref name="to"/> is open-ended when absent and must not precede the start.
    /// </summary>
    public async Task<AdminReservationPageResponse> ListAsync(
        DateOnly? from, DateOnly? to, Guid? spaceId, ReservationStatus? status, int page, int pageSize,
        CancellationToken cancellationToken)
    {
        var start = from ?? calendar.Today;
        if (to is { } end && end < start)
        {
            throw new ValidationException("to", "The end date must not be before the start date.");
        }

        var query = db.Reservations.AsNoTracking().Where(r => r.ReservationDate >= start);
        if (to is { } until)
        {
            query = query.Where(r => r.ReservationDate <= until);
        }

        if (spaceId is { } space)
        {
            query = query.Where(r => r.SpaceId == space);
        }

        if (status is { } filter)
        {
            query = query.Where(r => r.Status == filter);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(r => r.ReservationDate).ThenBy(r => r.CreatedAt).ThenBy(r => r.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new AdminReservationPageResponse
        {
            Items = items.Select(ToResponse).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
        };
    }

    /// <summary>
    /// Cancels a confirmed reservation with a simulated refund; the date becomes available again. A concurrent
    /// cancellation fails the row version check and is re-evaluated, ending as <c>reservation_already_cancelled</c>.
    /// </summary>
    public async Task<AdminReservationResponse> CancelAsync(Guid id, string reason, CancellationToken cancellationToken)
    {
        try
        {
            return await ApplyCancelAsync(id, reason, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return await ApplyCancelAsync(id, reason, cancellationToken);
        }
    }

    private async Task<AdminReservationResponse> ApplyCancelAsync(Guid id, string reason, CancellationToken cancellationToken)
    {
        var reservation = await db.Reservations.SingleOrDefaultAsync(r => r.Id == id, cancellationToken)
            ?? throw new NotFoundException();

        reservation.Cancel(reason, timeProvider.GetUtcNowForStorage());
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(reservation);
    }

    public static AdminReservationResponse ToResponse(Reservation reservation) => new()
    {
        Id = reservation.Id,
        Code = reservation.Code,
        Status = reservation.Status,
        Date = reservation.ReservationDate,
        SpaceId = reservation.SpaceId,
        SpaceName = reservation.SpaceNameSnapshot,
        PartySize = reservation.PartySize,
        Guests = reservation.Guests,
        CustomerName = reservation.CustomerName,
        CustomerPhone = reservation.CustomerPhone,
        PriceCents = reservation.PriceCents,
        RefundedCents = reservation.RefundedCents,
        CancellationReason = reservation.CancellationReason,
        CreatedAt = reservation.CreatedAt,
        CancelledAt = reservation.CancelledAt,
    };
}
