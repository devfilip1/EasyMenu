using EasyMenu.Application.Common;
using EasyMenu.Domain.Reservations;
using EasyMenu.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EasyMenu.IntegrationTests.Persistence;

/// <summary>
/// Schema guarantees of feature 002 (data-model "Índices e constraints"), exercised with raw SQL so the application
/// rules are bypassed: composite tenant FK, the partial unique index of confirmed reservations, per-establishment
/// codes, the weekdays CHECK, the soft-delete query filter and the 23505 → space_already_reserved mapping.
/// </summary>
public sealed class ReservationSchemaTests(EasyMenuApiFactory factory) : IntegrationTestBase(factory)
{
    private const string ForeignKeyViolation = "23503";
    private const string UniqueViolation = "23505";
    private const string CheckViolation = "23514";
    private const string SpaceDateConfirmedIndex = "ux_reservations_space_date_confirmed";
    private const string EstablishmentCodeIndex = "ux_reservations_establishment_code";

    private static readonly DateOnly Date = DateOnly.FromDateTime(DateTime.UtcNow.Date).AddDays(10);

    private async Task<(RegisteredOwner A, RegisteredOwner B, Guid SpaceOfA)> ArrangeAsync()
    {
        var a = await Api.RegisterOwnerAsync();
        var b = await Api.RegisterOwnerAsync();
        return (a, b, await Api.InsertSpaceSqlAsync(a.EstablishmentId));
    }

    private static async Task<PostgresException> ShouldFailWithAsync(Func<Task> act, string sqlState)
    {
        var exception = (await act.Should().ThrowAsync<PostgresException>()).Which;
        exception.SqlState.Should().Be(sqlState, exception.MessageText);
        return exception;
    }

    // ------------------------------------------------------------------ composite tenant FK

    [Fact]
    public async Task Reservation_of_b_pointing_to_a_space_of_a_violates_the_composite_foreign_key()
    {
        var (_, b, spaceOfA) = await ArrangeAsync();

        await ShouldFailWithAsync(() => Api.InsertReservationAsync(b.EstablishmentId, spaceOfA, Date), ForeignKeyViolation);
    }

    [Fact]
    public async Task Reservation_within_the_same_establishment_is_accepted()
    {
        var (a, _, spaceOfA) = await ArrangeAsync();

        await Api.InsertReservationAsync(a.EstablishmentId, spaceOfA, Date);
    }

    // ------------------------------------------------------------------ one confirmed reservation per space and date

    [Fact]
    public async Task Two_confirmed_reservations_of_the_same_space_and_date_violate_the_partial_unique_index()
    {
        var (a, _, spaceOfA) = await ArrangeAsync();
        await Api.InsertReservationAsync(a.EstablishmentId, spaceOfA, Date);

        var exception = await ShouldFailWithAsync(() => Api.InsertReservationAsync(a.EstablishmentId, spaceOfA, Date), UniqueViolation);

        exception.ConstraintName.Should().Be(SpaceDateConfirmedIndex);
    }

    [Fact]
    public async Task Cancelled_and_confirmed_reservations_on_the_same_date_are_accepted()
    {
        var (a, _, spaceOfA) = await ArrangeAsync();
        await Api.InsertReservationAsync(a.EstablishmentId, spaceOfA, Date, status: "cancelled");

        await Api.InsertReservationAsync(a.EstablishmentId, spaceOfA, Date);
        await Api.InsertReservationAsync(a.EstablishmentId, spaceOfA, Date, status: "cancelled");
    }

    [Fact]
    public async Task Same_space_on_different_dates_is_accepted()
    {
        var (a, _, spaceOfA) = await ArrangeAsync();

        await Api.InsertReservationAsync(a.EstablishmentId, spaceOfA, Date);
        await Api.InsertReservationAsync(a.EstablishmentId, spaceOfA, Date.AddDays(1));
    }

    // ------------------------------------------------------------------ reservation code

    [Fact]
    public async Task Repeated_code_in_the_same_establishment_violates_the_code_index()
    {
        var (a, _, spaceOfA) = await ArrangeAsync();
        await Api.InsertReservationAsync(a.EstablishmentId, spaceOfA, Date, code: "K7P4QZ");

        var exception = await ShouldFailWithAsync(
            () => Api.InsertReservationAsync(a.EstablishmentId, spaceOfA, Date.AddDays(1), code: "K7P4QZ"), UniqueViolation);

        exception.ConstraintName.Should().Be(EstablishmentCodeIndex);
    }

    [Fact]
    public async Task Repeated_code_even_of_a_cancelled_reservation_violates_the_code_index()
    {
        var (a, _, spaceOfA) = await ArrangeAsync();
        await Api.InsertReservationAsync(a.EstablishmentId, spaceOfA, Date, status: "cancelled", code: "K7P4QZ");

        var exception = await ShouldFailWithAsync(
            () => Api.InsertReservationAsync(a.EstablishmentId, spaceOfA, Date.AddDays(1), code: "K7P4QZ"), UniqueViolation);

        exception.ConstraintName.Should().Be(EstablishmentCodeIndex);
    }

    [Fact]
    public async Task Same_code_in_another_establishment_is_accepted()
    {
        var (a, b, spaceOfA) = await ArrangeAsync();
        var spaceOfB = await Api.InsertSpaceSqlAsync(b.EstablishmentId);
        await Api.InsertReservationAsync(a.EstablishmentId, spaceOfA, Date, code: "K7P4QZ");

        await Api.InsertReservationAsync(b.EstablishmentId, spaceOfB, Date, code: "K7P4QZ");
    }

    // ------------------------------------------------------------------ weekdays CHECK

    [Theory]
    [InlineData((short)0)]
    [InlineData((short)128)]
    public async Task Weekdays_mask_outside_one_to_one_hundred_twenty_seven_violates_the_check(short mask)
    {
        var a = await Api.RegisterOwnerAsync();

        await ShouldFailWithAsync(() => Api.InsertSpaceSqlAsync(a.EstablishmentId, weekdaysMask: mask), CheckViolation);
    }

    [Theory]
    [InlineData((short)1)]
    [InlineData((short)127)]
    public async Task Weekdays_mask_limits_are_accepted(short mask)
    {
        var a = await Api.RegisterOwnerAsync();

        await Api.InsertSpaceSqlAsync(a.EstablishmentId, weekdaysMask: mask);
    }

    // ------------------------------------------------------------------ soft delete and tenant filter

    [Fact]
    public async Task Deleted_space_is_hidden_by_the_tenant_query_filter()
    {
        var (a, b, active) = await ArrangeAsync();
        var deleted = await Api.InsertSpaceSqlAsync(a.EstablishmentId, name: "Removido", deletedAt: DateTimeOffset.UtcNow);

        await using var asA = FixedTenantContext.CreateDbContext(Factory.Services, a.EstablishmentId);
        await using var asB = FixedTenantContext.CreateDbContext(Factory.Services, b.EstablishmentId);

        (await asA.Set<Space>().Select(s => s.Id).ToListAsync()).Should().Equal(active);
        (await asA.Set<Space>().AnyAsync(s => s.Id == deleted)).Should().BeFalse();
        (await asB.Set<Space>().AnyAsync()).Should().BeFalse("B never sees spaces of A");
    }

    [Fact]
    public async Task Reservations_are_filtered_by_tenant()
    {
        var (a, b, spaceOfA) = await ArrangeAsync();
        await Api.InsertReservationAsync(a.EstablishmentId, spaceOfA, Date);

        await using var asA = FixedTenantContext.CreateDbContext(Factory.Services, a.EstablishmentId);
        await using var asB = FixedTenantContext.CreateDbContext(Factory.Services, b.EstablishmentId);

        (await asA.Set<Reservation>().CountAsync()).Should().Be(1);
        (await asB.Set<Reservation>().CountAsync()).Should().Be(0);
    }

    // ------------------------------------------------------------------ 23505 → space_already_reserved

    [Fact]
    public async Task Confirmed_duplicate_saved_through_the_context_maps_to_space_already_reserved()
    {
        var (a, _, spaceOfA) = await ArrangeAsync();
        await Api.InsertReservationAsync(a.EstablishmentId, spaceOfA, Date);

        await using var db = FixedTenantContext.CreateDbContext(Factory.Services, a.EstablishmentId);
        var space = await db.Set<Space>().SingleAsync(s => s.Id == spaceOfA);
        db.Add(Reservation.Confirm(space, Date, Date, Date, ["Ana"], "Maria", "11987654321", "W2X3Y4", new string('t', 43), "fake_tx", DateTimeOffset.UtcNow));

        var exception = (await ((Func<Task>)(() => db.SaveChangesAsync())).Should().ThrowAsync<UniqueConstraintViolationException>()).Which;

        exception.ConstraintName.Should().Be(SpaceDateConfirmedIndex);
        UniqueConstraints.ErrorCodeFor(exception.ConstraintName).Should().Be("space_already_reserved");
    }

    [Fact]
    public void Unique_constraint_mapping_knows_the_reservation_index_but_not_the_retry_indexes()
    {
        UniqueConstraints.ErrorCodeFor(SpaceDateConfirmedIndex).Should().Be("space_already_reserved");
        UniqueConstraints.ErrorCodeFor(EstablishmentCodeIndex).Should().BeNull("code collisions are retried, not reported");
        UniqueConstraints.ErrorCodeFor("ux_reservations_public_token").Should().BeNull("token collisions are retried, not reported");
    }
}
