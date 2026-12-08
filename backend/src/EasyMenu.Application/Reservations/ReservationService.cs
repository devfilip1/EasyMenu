using EasyMenu.Application.Abstractions;
using EasyMenu.Application.Common;
using EasyMenu.Application.Menu;
using EasyMenu.Domain.Common;
using EasyMenu.Domain.Establishments;
using EasyMenu.Domain.Orders;
using EasyMenu.Domain.Reservations;
using Microsoft.EntityFrameworkCore;

namespace EasyMenu.Application.Reservations;

/// <summary>
/// Anonymous reservation of a space for one date (FR-010..FR-013), following the checkout pattern of 001: price
/// from the server (snapshot), simulated payment, code/token retried on collision. No tenant here: the filters are
/// bypassed explicitly and every query is scoped to the slug's establishment.
/// </summary>
public sealed class ReservationService(
    IAppDbContext db,
    IBusinessCalendar calendar,
    IReservationCodeGenerator codes,
    IPaymentGateway paymentGateway,
    TimeProvider timeProvider)
{
    public const string SpaceUnavailable = "space_unavailable";
    public const string PaymentDeclined = "payment_declined";

    private const int MaxIdentifierAttempts = 5;

    /// <summary>Validation order of 002 research R16 (the schema step is the request model validation).</summary>
    public async Task<PublicReservationResponse> PlaceAsync(
        string slug, PlaceReservationRequest request, CancellationToken cancellationToken)
    {
        // 2. phone, before the slug.
        BrazilianPhone.Normalize(request.CustomerPhone);

        // 3. slug.
        var establishment = await db.Establishments.AsNoTracking().SingleOrDefaultAsync(e => e.Slug == slug, cancellationToken)
            ?? throw new NotFoundException(PublicMenuService.EstablishmentNotFound);

        // 4. space: unknown or of another establishment is unavailable too (deleted and inactive are checked by the domain).
        var space = await db.Spaces.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(s => s.EstablishmentId == establishment.Id && s.Id == request.SpaceId, cancellationToken)
            ?? throw new DomainException(SpaceUnavailable);

        // 4-7 and name/phone: the domain, with the price of the space now (snapshot).
        var reservation = Reservation.Confirm(space, request.Date, calendar.Today, calendar.MaxReservationDate,
            request.PartySize, request.CustomerName, request.CustomerPhone, codes.Generate(), PublicToken.Generate(),
            paymentTransactionId: null, timeProvider.GetUtcNowForStorage());

        // 8. already reserved: checked before charging; the partial unique index settles races (409 as well).
        if (await IsReservedAsync(space.Id, reservation.ReservationDate, cancellationToken))
        {
            throw new ConflictException(ErrorCodes.SpaceAlreadyReserved);
        }

        // 9. payment: a free space is not charged (002 R7).
        if (reservation.PriceCents > 0)
        {
            var payment = await paymentGateway.ChargeAsync(
                new PaymentRequest(establishment.Id, reservation.Id, reservation.PriceCents), cancellationToken);
            if (!payment.Approved)
            {
                throw new DomainException(PaymentDeclined);
            }

            reservation.RecordPayment(payment.TransactionId ?? string.Empty);
        }

        db.Reservations.Add(reservation);
        await SaveWithFreshIdentifiersOnCollisionAsync(reservation, cancellationToken);

        return ReservationMappings.ToPublicReservation(reservation, establishment);
    }

    /// <summary>
    /// The guest's reservation page (FR-014): looked up only by the unguessable public token, with the snapshot of
    /// the confirmation, so it survives later changes or the removal of the space.
    /// </summary>
    public async Task<PublicReservationResponse> GetByPublicTokenAsync(string publicToken, CancellationToken cancellationToken)
    {
        var reservation = await db.Reservations.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(r => r.PublicToken == publicToken, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.ReservationNotFound);
        var establishment = await db.Establishments.AsNoTracking()
            .SingleAsync(e => e.Id == reservation.EstablishmentId, cancellationToken);

        return ReservationMappings.ToPublicReservation(reservation, establishment);
    }

    private Task<bool> IsReservedAsync(Guid spaceId, DateOnly date, CancellationToken cancellationToken) =>
        db.Reservations.IgnoreQueryFilters().AnyAsync(
            r => r.SpaceId == spaceId && r.ReservationDate == date && r.Status == ReservationStatus.Confirmed,
            cancellationToken);

    // Codes are unique per establishment and tokens globally: on a collision the reservation gets new
    // identifiers and is saved again. A collision on the date index is a real conflict and propagates (409).
    private async Task SaveWithFreshIdentifiersOnCollisionAsync(Reservation reservation, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return;
            }
            catch (UniqueConstraintViolationException exception) when (attempt < MaxIdentifierAttempts
                && exception.ConstraintName is UniqueConstraints.ReservationEstablishmentCode or UniqueConstraints.ReservationPublicToken)
            {
                reservation.ReassignIdentifiers(codes.Generate(), PublicToken.Generate());
            }
        }
    }
}
