using EasyMenu.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EasyMenu.IntegrationTests.Infrastructure;

/// <summary>
/// Scenario helpers for feature 002 (spaces and reservations). The <c>*SqlAsync</c> helpers write straight to the
/// database (no tenant, no domain rules): for persistence tests and for scenarios that need data before the API exists.
/// </summary>
public sealed partial class ApiDriver
{
    /// <summary>Bit per <see cref="DayOfWeek"/> (Sunday = 1), as stored in <c>spaces.weekdays_mask</c>.</summary>
    public const short AllWeekdaysMask = 127;

    // ------------------------------------------------------------------ spaces (API)

    /// <summary>A valid <c>SpaceRequest</c>: "Camarote 1", 12 people, R$ 500,00, Friday and Saturday, active.</summary>
    public static SpaceRequest DefaultSpace(string name = "Camarote 1") =>
        new(name, "Vista para o palco", 12, 50_000, true, ["friday", "saturday"]);

    /// <summary><c>POST /api/spaces</c> (raw response).</summary>
    public Task<HttpResponseMessage> PostSpaceAsync(string? token, object request) =>
        CreateClient(token).PostAsync("/api/spaces", System.Net.Http.Json.JsonContent.Create(request, request.GetType(), options: Json));

    /// <summary>Creates a space through the API (fails the test if not 2xx).</summary>
    public async Task<SpaceDto> CreateSpaceAsync(string ownerToken, SpaceRequest? request = null) =>
        await ReadSuccessAsync<SpaceDto>(await PostSpaceAsync(ownerToken, request ?? DefaultSpace()), "create space");

    /// <summary><c>GET /api/spaces</c> (fails the test if not 2xx).</summary>
    public async Task<IReadOnlyList<SpaceDto>> ListSpacesAsync(string ownerToken) =>
        await ReadSuccessAsync<List<SpaceDto>>(await CreateClient(ownerToken).GetAsync("/api/spaces"), "list spaces");

    /// <summary>"Today" as the API sees it: the fake clock in America/Sao_Paulo (002 research R1).</summary>
    public DateOnly TodayInSaoPaulo() =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(factory.Clock.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo")).DateTime);

    /// <summary>Reads one column of a reservation with raw SQL (e.g. to check snapshots).</summary>
    public async Task<T> ReadReservationColumnAsync<T>(Guid reservationId, string column)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sql = column switch
        {
            "space_name_snapshot" => """SELECT space_name_snapshot AS "Value" FROM reservations WHERE id = {0}""",
            "price_cents" => """SELECT price_cents AS "Value" FROM reservations WHERE id = {0}""",
            "status" => """SELECT status AS "Value" FROM reservations WHERE id = {0}""",
            "refunded_cents" => """SELECT refunded_cents AS "Value" FROM reservations WHERE id = {0}""",
            "cancellation_reason" => """SELECT cancellation_reason AS "Value" FROM reservations WHERE id = {0}""",
            _ => throw new ArgumentOutOfRangeException(nameof(column), column, "Add the column to ReadReservationColumnAsync."),
        };
        return await db.Database.SqlQueryRaw<T>(sql, reservationId).SingleAsync();
    }

    // ------------------------------------------------------------------ raw SQL

    /// <summary>Runs raw SQL against the test database (outside any tenant).</summary>
    public async Task ExecuteSqlAsync(FormattableString sql)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlAsync(sql);
    }

    /// <summary>Inserts a space with raw SQL and returns its id.</summary>
    public async Task<Guid> InsertSpaceSqlAsync(
        Guid establishmentId,
        string name = "Camarote SQL",
        int capacity = 12,
        long priceCents = 50_000,
        bool isActive = true,
        short weekdaysMask = AllWeekdaysMask,
        DateTimeOffset? deletedAt = null)
    {
        var id = Guid.CreateVersion7();
        var now = DateTimeOffset.UtcNow;
        await ExecuteSqlAsync($"""
            INSERT INTO spaces (id, establishment_id, name, description, photo_path, capacity, price_cents, is_active, weekdays_mask, created_at, deleted_at)
            VALUES ({id}, {establishmentId}, {name}, NULL, NULL, {capacity}, {priceCents}, {isActive}, {weekdaysMask}, {now}, {deletedAt})
            """);
        return id;
    }

    /// <summary>Inserts a reservation with raw SQL (status <c>confirmed</c> or <c>cancelled</c>) and returns its id.</summary>
    public async Task<Guid> InsertReservationAsync(
        Guid establishmentId,
        Guid spaceId,
        DateOnly date,
        string status = "confirmed",
        string? code = null,
        string spaceName = "Camarote SQL",
        long priceCents = 50_000)
    {
        var id = Guid.CreateVersion7();
        var token = $"{Guid.NewGuid():N}{Guid.NewGuid():N}"[..43];
        code ??= Domain.Orders.PickupCode.Generate() + "22";
        var now = DateTimeOffset.UtcNow;
        DateTimeOffset? cancelledAt = status == "cancelled" ? now : null;
        var reason = status == "cancelled" ? "Cancelada via SQL" : null;
        await ExecuteSqlAsync($"""
            INSERT INTO reservations (id, establishment_id, space_id, public_token, code, reservation_date, party_size,
                customer_name, customer_phone, space_name_snapshot, price_cents, status, payment_transaction_id,
                created_at, cancelled_at, cancellation_reason, refunded_cents)
            VALUES ({id}, {establishmentId}, {spaceId}, {token}, {code}, {date}, 4,
                'Cliente SQL', '11987654321', {spaceName}, {priceCents}, {status}, NULL,
                {now}, {cancelledAt}, {reason}, NULL)
            """);
        return id;
    }
}

/// <summary>Contract <c>SpaceRequest</c>; weekdays as contract strings (<c>sunday</c>…<c>saturday</c>).</summary>
public sealed record SpaceRequest(
    string Name,
    string? Description,
    int Capacity,
    long PriceCents,
    bool IsActive,
    IReadOnlyList<string> Weekdays);

/// <summary>Contract <c>Space</c>.</summary>
public sealed record SpaceDto(
    Guid Id,
    string Name,
    string? Description,
    string? PhotoUrl,
    int Capacity,
    long PriceCents,
    bool IsActive,
    IReadOnlyList<string> Weekdays);

/// <summary>Contract <c>CancelReservationRequest</c>.</summary>
public sealed record CancelReservationRequest(string? Reason);
