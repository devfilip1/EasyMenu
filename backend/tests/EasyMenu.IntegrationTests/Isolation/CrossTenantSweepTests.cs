using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using EasyMenu.IntegrationTests.Contract;
using EasyMenu.IntegrationTests.Infrastructure;
using FluentAssertions;

namespace EasyMenu.IntegrationTests.Isolation;

/// <summary>
/// SC-005 / constitution III sweep. The operations come from contracts/openapi.yaml, so every authenticated
/// operation that takes an id is covered automatically (including future ones): with A's ids and B's token the
/// answer is 404 <c>not_found</c> (or 403 when B's role cannot use the endpoint), A's data stays intact, and no
/// listing of B contains any id of A.
/// Operations still marked <c>x-pending: true</c> are skipped: each one joins the sweep as soon as the Dev removes
/// the flag, and its ResolvePath/BodyFor mapping must already exist (the 002 ones do).
/// </summary>
public sealed class CrossTenantSweepTests(EasyMenuApiFactory factory) : IntegrationTestBase(factory)
{
    private static readonly string[] HttpMethods = ["get", "put", "post", "delete", "patch"];

    private static readonly JsonObject Contract = OpenApiDocuments.LoadContract();

    private static IEnumerable<(string Method, string Path)> AuthenticatedOperations()
    {
        foreach (var (path, item) in Contract["paths"]!.AsObject())
        {
            foreach (var method in HttpMethods)
            {
                if (item![method] is JsonObject operation
                    && !(operation["security"] is JsonArray { Count: 0 })
                    && !OpenApiContractComparer.IsPending(operation))
                {
                    yield return (method.ToUpperInvariant(), path);
                }
            }
        }
    }

    private static IEnumerable<string> ListingPaths() =>
        AuthenticatedOperations().Where(o => o.Method == "GET" && !o.Path.Contains('{')).Select(o => o.Path).Distinct();

    /// <summary>Space reservations (002) are released as soon as any of their authenticated operations is not pending.</summary>
    private static bool ReservationsReleased() =>
        AuthenticatedOperations().Any(o => o.Path.StartsWith("/api/spaces", StringComparison.Ordinal)
            || o.Path.StartsWith("/api/reservations", StringComparison.Ordinal));

    public static TheoryData<string, string, string> ByIdOperations()
    {
        var data = new TheoryData<string, string, string>();
        foreach (var (method, path) in AuthenticatedOperations().Where(o => o.Path.Contains('{')))
        {
            data.Add(method, path, "owner");
            data.Add(method, path, "kitchen");
        }

        return data;
    }

    public static TheoryData<string, string> ListOperations()
    {
        var data = new TheoryData<string, string>();
        foreach (var path in ListingPaths())
        {
            data.Add(path, "owner");
            data.Add(path, "kitchen");
        }

        return data;
    }

    // ------------------------------------------------------------------ scenario

    private sealed record Tenant(
        RegisteredOwner Owner,
        string KitchenToken,
        DefaultMenu Menu,
        StaffMemberDto Staff,
        KitchenOrderDto Order,
        PublicOrderDto PublicOrder,
        Guid? SpaceId,
        Guid? ReservationId)
    {
        public IEnumerable<Guid> Ids =>
            new[]
            {
                Owner.EstablishmentId, Owner.UserId, Staff.Id, Order.Id,
                Menu.Drinks.Id, Menu.Porcoes.Id, Menu.Caipirinha.Id, Menu.Chopp.Id, Menu.Batata.Id,
            }.Concat(new[] { SpaceId, ReservationId }.OfType<Guid>());
    }

    private async Task<Tenant> ArrangeTenantAsync()
    {
        var owner = await Api.RegisterOwnerAsync();
        var menu = await Api.CreateMenuAsync(owner.Token);
        var (staff, password) = await Api.CreateStaffAsync(owner.Token);
        var kitchenToken = (await Api.LoginAsync(staff.Email, password)).AccessToken;
        var (placed, order) = await Api.PlaceKitchenOrderAsync(owner, "Cliente",
            new PlaceOrderLine(menu.Caipirinha.Id, 1), new PlaceOrderLine(menu.Batata.Id, 1));

        // 002 data only once its tables exist (some 002 operation released); raw SQL keeps the sweep independent
        // of the public reservation endpoint.
        Guid? spaceId = null;
        Guid? reservationId = null;
        if (ReservationsReleased())
        {
            spaceId = await Api.InsertSpaceSqlAsync(owner.EstablishmentId, name: "Camarote do sweep");
            reservationId = await Api.InsertReservationAsync(owner.EstablishmentId, spaceId.Value,
                DateOnly.FromDateTime(DateTime.UtcNow.Date).AddDays(10), spaceName: "Camarote do sweep");
        }

        return new Tenant(owner, kitchenToken, menu, staff, order, placed, spaceId, reservationId);
    }

    /// <summary>Everything A can see through the released listings, to prove B's attempts changed nothing.</summary>
    private async Task<string> SnapshotAsync(Tenant a)
    {
        var owner = Api.CreateClient(a.Owner.Token);
        var parts = new List<string>();
        foreach (var route in ListingPaths())
        {
            parts.Add($"{route}: {await (await owner.GetAsync(route)).Content.ReadAsStringAsync()}");
        }

        return string.Join("\n", parts);
    }

    /// <summary>Path with A's ids; fails explicitly when the contract gains a parameter this sweep does not know.</summary>
    private static string ResolvePath(string path, Tenant a)
    {
        var resolved = path
            .Replace("/api/categories/{id}", $"/api/categories/{a.Menu.Drinks.Id}")
            .Replace("/api/menu-items/{id}", $"/api/menu-items/{a.Menu.Batata.Id}")
            .Replace("/api/staff/{id}", $"/api/staff/{a.Staff.Id}")
            .Replace("{orderId}", a.Order.Id.ToString())
            .Replace("{station}", "bar");

        // 002 (space reservations).
        if (a.SpaceId is { } spaceId)
        {
            resolved = resolved.Replace("/api/spaces/{id}", $"/api/spaces/{spaceId}");
        }

        if (a.ReservationId is { } reservationId)
        {
            resolved = resolved.Replace("{reservationId}", reservationId.ToString());
        }

        resolved.Should().NotContain("{", "CrossTenantSweepTests must learn how to fill the parameters of {0}", path);
        return resolved;
    }

    /// <summary>A body that is valid for B (so validation never answers before the tenant check).</summary>
    private static HttpContent? BodyFor(string method, string path, Tenant a, Tenant b)
    {
        if (method is not ("PUT" or "POST" or "PATCH"))
        {
            return null;
        }

        object? body = path switch
        {
            "/api/categories/{id}" => new CategoryRequest("Hackeada"),
            "/api/categories/{id}/items/order" => new ReorderRequest([a.Menu.Caipirinha.Id, a.Menu.Chopp.Id]),
            "/api/menu-items/{id}" => new MenuItemRequest(b.Menu.Drinks.Id, "Hackeado", null, 1, null, true, "bar"),
            "/api/menu-items/{id}/availability" => new AvailabilityRequest(false),
            "/api/kitchen/orders/{orderId}/parts/{station}/status" => new UpdatePartStatusRequest("ready"),
            // The right code of A's order: only the tenant check may refuse it.
            "/api/kitchen/orders/{orderId}/pickup" => new ConfirmPickupRequest(a.Order.PickupCode),
            // 002 (space reservations).
            "/api/spaces" or "/api/spaces/{id}" => new SpaceRequest("Hackeado", null, 4, 0, true, ["friday"]),
            "/api/reservations/{reservationId}/cancel" => new CancelReservationRequest("Cancelada pelo sweep"),
            _ => null,
        };

        if (path is "/api/menu-items/{id}/photo" or "/api/spaces/{id}/photo")
        {
            var file = new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01, 0xFF, 0xD9]);
            file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            return new MultipartFormDataContent { { file, "file", "a.jpg" } };
        }

        return body is null ? null : JsonContent.Create(body, body.GetType(), options: ApiDriver.Json);
    }

    /// <summary>Kitchen may only use the kitchen panel (and /api/auth/me); every other authenticated route is owner-only.</summary>
    private static bool KitchenMayUse(string path) => path.StartsWith("/api/kitchen/", StringComparison.Ordinal) || path == "/api/auth/me";

    // ------------------------------------------------------------------ tests

    [Theory]
    [MemberData(nameof(ByIdOperations))]
    public async Task Ids_of_a_with_token_of_b_give_404_or_403_and_change_nothing(string method, string path, string principal)
    {
        var a = await ArrangeTenantAsync();
        var b = await ArrangeTenantAsync();
        var before = await SnapshotAsync(a);
        var token = principal == "owner" ? b.Owner.Token : b.KitchenToken;
        using var request = new HttpRequestMessage(new HttpMethod(method), ResolvePath(path, a)) { Content = BodyFor(method, path, a, b) };

        var response = await Api.CreateClient(token).SendAsync(request);

        var problem = await ApiDriver.ReadProblemAsync(response);
        var expected = principal == "kitchen" && !KitchenMayUse(path) ? 403 : 404;
        problem.Status.Should().Be(expected, "{0} {1} as {2} of B: {3}", method, path, principal, problem.RawBody);
        if (expected == 404)
        {
            problem.MediaType.Should().Be("application/problem+json", "a 404 from the tenant check, not a missing route");
            problem.Code.Should().Be("not_found");
        }

        (await SnapshotAsync(a)).Should().Be(before, "B must not change anything of A through {0} {1}", method, path);
    }

    [Theory]
    [MemberData(nameof(ListOperations))]
    public async Task Listings_of_b_never_contain_ids_of_a(string path, string principal)
    {
        var a = await ArrangeTenantAsync();
        var b = await ArrangeTenantAsync();
        var token = principal == "owner" ? b.Owner.Token : b.KitchenToken;

        var response = await Api.CreateClient(token).GetAsync(path);
        var body = await response.Content.ReadAsStringAsync();

        if (principal == "kitchen" && !KitchenMayUse(path))
        {
            response.StatusCode.Should().Be(HttpStatusCode.Forbidden, "{0} is owner-only: {1}", path, body);
            return;
        }

        response.StatusCode.Should().Be(HttpStatusCode.OK, "{0} as {1} of B: {2}", path, principal, body);
        foreach (var id in a.Ids)
        {
            body.Should().NotContainEquivalentOf(id.ToString(), "{0} of B must not expose ids of A", path);
        }

        body.Should().NotContain(a.PublicOrder.PublicToken, "{0} of B must not expose A's order token", path);
    }

    /// <summary>
    /// 002 T046 (FR-024, FR-025, SC-006): the kitchen role is refused (403 <c>forbidden</c>) on every released operation of
    /// /api/spaces* and /api/reservations*, with or without an id, even on its own establishment's data; nothing changes.
    /// The by-id 404s for B and the listings without ids of A are covered by the two theories above once released.
    /// A <c>[Fact]</c> with a loop (not a theory) so it also passes while every 002 operation is still x-pending.
    /// </summary>
    [Fact]
    public async Task Kitchen_gets_403_on_every_released_space_and_reservation_operation()
    {
        var reservationOperations = AuthenticatedOperations()
            .Where(o => o.Path.StartsWith("/api/spaces", StringComparison.Ordinal) || o.Path.StartsWith("/api/reservations", StringComparison.Ordinal))
            .ToList();
        if (reservationOperations.Count == 0)
        {
            return; // nothing of 002 released yet
        }

        var a = await ArrangeTenantAsync();
        var b = await ArrangeTenantAsync();
        var before = await SnapshotAsync(a);
        var failures = new List<string>();

        foreach (var (method, path) in reservationOperations)
        {
            foreach (var (who, token) in new[] { ("kitchen of A", a.KitchenToken), ("kitchen of B", b.KitchenToken) })
            {
                using var request = new HttpRequestMessage(new HttpMethod(method), ResolvePath(path, a)) { Content = BodyFor(method, path, a, b) };
                var problem = await ApiDriver.ReadProblemAsync(await Api.CreateClient(token).SendAsync(request));
                if (problem.Status != 403 || problem.Code != "forbidden")
                {
                    failures.Add($"{method} {path} as {who}: {problem.Status} {problem.RawBody}");
                }
            }
        }

        failures.Should().BeEmpty("the kitchen never manages spaces or reservations");
        (await SnapshotAsync(a)).Should().Be(before);
    }

    [Fact]
    public void Sweep_covers_every_authenticated_operation_with_an_id_in_the_contract()
    {
        var byId = ByIdOperations().Count;
        var listings = ListOperations().Count;

        // Sanity: the MVP contract has 13 authenticated by-id operations and 7 authenticated listings (× 2 principals).
        byId.Should().BeGreaterThanOrEqualTo(2 * 13);
        listings.Should().BeGreaterThanOrEqualTo(2 * 7);
    }

    [Fact]
    public void Pending_operations_are_left_out_of_the_sweep()
    {
        var pending = Contract["paths"]!.AsObject()
            .SelectMany(p => HttpMethods
                .Where(m => p.Value![m] is JsonObject op && OpenApiContractComparer.IsPending(op))
                .Select(m => (Method: m.ToUpperInvariant(), Path: p.Key)))
            .ToList();

        AuthenticatedOperations().Should().NotIntersectWith(pending, "x-pending operations join the sweep only once released");
    }

    [Fact]
    public void Every_released_by_id_operation_has_a_path_mapping()
    {
        // Every 002 parameter is mapped up front, so releasing an operation never breaks the sweep for lack of mapping.
        var fake = new Tenant(
            new RegisteredOwner("t", Guid.NewGuid(), Guid.NewGuid(), "e", "p", null!),
            "k",
            new DefaultMenu(
                new CategoryDto(Guid.NewGuid(), "D", 0, 0), new CategoryDto(Guid.NewGuid(), "P", 1, 0),
                null!, null!, new MenuItemDto(Guid.NewGuid(), Guid.NewGuid(), "B", null, null, 1, null, 1, true, "kitchen", 0)),
            new StaffMemberDto(Guid.NewGuid(), "S", "s@x", true, DateTimeOffset.UtcNow),
            new KitchenOrderDto(Guid.NewGuid(), "K7P4", null, "paid", DateTimeOffset.UtcNow, []),
            null!,
            Guid.NewGuid(),
            Guid.NewGuid());
        var everyAuthenticatedPathWithId = Contract["paths"]!.AsObject()
            .Where(p => p.Key.Contains('{') && HttpMethods.Any(m => p.Value![m] is JsonObject op && !(op["security"] is JsonArray { Count: 0 })))
            .Select(p => p.Key);

        foreach (var path in everyAuthenticatedPathWithId)
        {
            ResolvePath(path, fake).Should().NotContain("{", "{0} (pending or not) needs a mapping", path);
        }
    }
}
