using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using EasyMenu.Application.Abstractions;
using EasyMenu.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EasyMenu.IntegrationTests.PublicReservations;

/// <summary>
/// POST /api/public/establishments/{slug}/reservations (002 FR-008..FR-014, research R3, R4, R7, R9, R16):
/// paid on confirmation with the CURRENT space price, validation order, one confirmed reservation per space and date.
/// </summary>
public sealed partial class PlaceReservationTests(EasyMenuApiFactory factory) : IntegrationTestBase(factory)
{
    private const int ConcurrentRounds = 10;

    private static readonly string[] AllDays = ["sunday", "monday", "tuesday", "wednesday", "thursday", "friday", "saturday"];

    [GeneratedRegex("^[2-9A-HJKMNP-Z]{6}$")]
    private static partial Regex CodeFormat();

    [GeneratedRegex("^[A-Za-z0-9_-]{43}$")]
    private static partial Regex TokenFormat();

    private static string SlugOf(RegisteredOwner owner) => owner.Response.User.Establishment.Slug;

    /// <summary><paramref name="partySize"/> is the reserver plus generated guests, unless <paramref name="guests"/> is given.</summary>
    private PlaceReservationRequest Request(SpaceDto space, DateOnly? date = null, int partySize = 4,
        string customerName = "Maria", string customerPhone = "(11) 98765-4321", IReadOnlyList<string>? guests = null) =>
        new(space.Id, date ?? Api.Next(DayOfWeek.Friday),
            guests ?? Enumerable.Range(1, partySize - 1).Select(i => $"Convidado {i}").ToList(), customerName, customerPhone);

    private async Task<(RegisteredOwner Owner, SpaceDto Space)> ArrangeAsync(SpaceRequest? space = null)
    {
        var owner = await Api.RegisterOwnerAsync();
        return (owner, await Api.CreateSpaceAsync(owner.Token, space));
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, int status, string code)
    {
        var problem = await ApiDriver.ReadProblemAsync(response);
        problem.Status.Should().Be(status, problem.RawBody);
        problem.MediaType.Should().Be("application/problem+json");
        problem.Code.Should().Be(code);
    }

    // ------------------------------------------------------------------ success

    [Fact]
    public async Task Returns_201_with_a_confirmed_public_reservation()
    {
        var (owner, space) = await ArrangeAsync();
        var friday = Api.Next(DayOfWeek.Friday);

        var response = await Api.PostReservationAsync(SlugOf(owner), Request(space, friday, partySize: 10, customerName: "  Maria  "));

        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var reservation = await ApiDriver.ReadSuccessAsync<PublicReservationDto>(response, "reservation");
        reservation.Code.Should().MatchRegex(CodeFormat());
        reservation.PublicToken.Should().MatchRegex(TokenFormat());
        reservation.Status.Should().Be("confirmed");
        reservation.Date.Should().Be(friday);
        reservation.PartySize.Should().Be(10);
        reservation.CustomerName.Should().Be("Maria");
        reservation.CustomerPhoneLast4.Should().Be("4321");
        reservation.SpaceName.Should().Be("Camarote 1");
        reservation.PriceCents.Should().Be(50_000);
        reservation.RefundedCents.Should().BeNull();
        reservation.CancellationReason.Should().BeNull();
        reservation.CancelledAt.Should().BeNull();
        reservation.CreatedAt.Should().BeCloseTo(Factory.Clock.GetUtcNow(), TimeSpan.FromSeconds(5));
        reservation.Establishment.Should().Be(new PublicEstablishmentDto(owner.Response.User.Establishment.Name, SlugOf(owner)));
    }

    [Fact]
    public async Task Json_never_contains_the_full_phone()
    {
        var (owner, space) = await ArrangeAsync();

        var body = await (await Api.PostReservationAsync(SlugOf(owner), Request(space))).Content.ReadAsStringAsync();

        body.Should().Contain("4321", "sanity: the last 4 digits are there");
        body.Should().NotContain("98765").And.NotContain("11987654321").And.NotContain("customerPhone\"");
    }

    [Fact]
    public async Task Prices_and_totals_sent_by_the_client_are_ignored()
    {
        var (owner, space) = await ArrangeAsync();
        var body = new
        {
            spaceId = space.Id,
            date = Api.Next(DayOfWeek.Friday),
            guests = new[] { "Ana" },
            partySize = 1,
            customerName = "Esperta",
            customerPhone = "11987654321",
            priceCents = 1,
            totalCents = 1,
            payment = new { approved = true },
        };

        var reservation = await ApiDriver.ReadSuccessAsync<PublicReservationDto>(await Api.PostReservationAsync(SlugOf(owner), body), "reservation");

        reservation.PriceCents.Should().Be(50_000);
        reservation.PartySize.Should().Be(2, "the party comes from the guest list, never from a partySize sent by the client");
    }

    // ------------------------------------------------------------------ guest list

    [Fact]
    public async Task Guest_names_are_trimmed_returned_to_the_guest_and_shown_to_the_owner()
    {
        var (owner, space) = await ArrangeAsync();

        var reservation = await Api.PlaceReservationAsync(SlugOf(owner), Request(space, guests: ["  Ana  ", "Bruno"]));

        reservation.PartySize.Should().Be(3);
        reservation.Guests.Should().Equal("Ana", "Bruno");
        (await ApiDriver.ReadSuccessAsync<PublicReservationDto>(await Api.GetPublicReservationResponseAsync(reservation.PublicToken), "get"))
            .Guests.Should().Equal("Ana", "Bruno");
        var agenda = await Api.ListReservationsAsync(owner.Token);
        agenda.Items.Should().ContainSingle().Which.Guests.Should().Equal("Ana", "Bruno");
    }

    [Fact]
    public async Task Missing_guests_is_a_party_of_one()
    {
        var (owner, space) = await ArrangeAsync();
        var body = new { spaceId = space.Id, date = Api.Next(DayOfWeek.Friday), customerName = "Maria", customerPhone = "11987654321" };

        var reservation = await ApiDriver.ReadSuccessAsync<PublicReservationDto>(await Api.PostReservationAsync(SlugOf(owner), body), "reservation");

        reservation.PartySize.Should().Be(1);
        reservation.Guests.Should().BeEmpty();
    }

    [Fact]
    public async Task Space_without_guest_list_keeps_no_party_size()
    {
        var (owner, space) = await ArrangeAsync(ApiDriver.DefaultSpace() with { GuestListEnabled = false });

        var reservation = await Api.PlaceReservationAsync(SlugOf(owner), Request(space, guests: []));

        reservation.PartySize.Should().BeNull();
        reservation.Guests.Should().BeEmpty();
    }

    [Fact]
    public async Task Guests_for_a_space_without_guest_list_return_400_validation_failed()
    {
        var (owner, space) = await ArrangeAsync(ApiDriver.DefaultSpace() with { GuestListEnabled = false });

        await AssertProblemAsync(await Api.PostReservationAsync(SlugOf(owner), Request(space, guests: ["Ana"])), 400, "validation_failed");
    }

    [Fact]
    public async Task Price_changed_by_the_owner_after_the_availability_is_the_one_recorded()
    {
        var (owner, space) = await ArrangeAsync();
        await Api.GetAvailabilityAsync(SlugOf(owner), space.Id);
        (await Api.CreateClient(owner.Token).PutAsJsonAsync($"/api/spaces/{space.Id}",
            ApiDriver.DefaultSpace() with { PriceCents = 65_000 }, ApiDriver.Json)).StatusCode.Should().Be(HttpStatusCode.OK);

        var reservation = await Api.PlaceReservationAsync(SlugOf(owner), Request(space));

        reservation.PriceCents.Should().Be(65_000);
    }

    // ------------------------------------------------------------------ payment (spy gateway)

    private sealed class SpyPaymentGateway : IPaymentGateway
    {
        public ConcurrentQueue<PaymentRequest> Charges { get; } = new();

        public Task<PaymentResult> ChargeAsync(PaymentRequest request, CancellationToken cancellationToken)
        {
            Charges.Enqueue(request);
            return Task.FromResult(new PaymentResult(true, $"spy_{Guid.NewGuid():N}"));
        }
    }

    private WebApplicationFactory<Program> WithSpyGateway(SpyPaymentGateway spy) =>
        Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IPaymentGateway>();
            services.AddSingleton<IPaymentGateway>(spy);
        }));

    [Fact]
    public async Task Free_space_is_confirmed_without_charging()
    {
        var (owner, space) = await ArrangeAsync(ApiDriver.DefaultSpace() with { PriceCents = 0 });
        var spy = new SpyPaymentGateway();
        await using var host = WithSpyGateway(spy);

        var reservation = await Api.PlaceReservationAsync(SlugOf(owner), Request(space), host.CreateClient());

        reservation.Status.Should().Be("confirmed");
        reservation.PriceCents.Should().Be(0);
        spy.Charges.Should().BeEmpty("nothing is charged for a free space");
    }

    [Fact]
    public async Task Paid_space_charges_the_price_with_the_reservation_as_reference()
    {
        var (owner, space) = await ArrangeAsync();
        var spy = new SpyPaymentGateway();
        await using var host = WithSpyGateway(spy);

        var reservation = await Api.PlaceReservationAsync(SlugOf(owner), Request(space), host.CreateClient());

        var charge = spy.Charges.Should().ContainSingle().Which;
        charge.AmountCents.Should().Be(50_000);
        charge.EstablishmentId.Should().Be(owner.EstablishmentId);
        charge.ReferenceId.Should().Be(await Api.ReservationIdByTokenAsync(reservation.PublicToken));
    }

    // ------------------------------------------------------------------ validation order (R16)

    public static TheoryData<string, string> SchemaViolations => new()
    {
        { "customerName", "" },
        { "customerName", "   " },
        { "customerName", new string('m', 61) },
        { "guest", "" },
        { "guest", "   " },
        { "guest", new string('g', 61) },
        { "missing", "" },
    };

    [Theory]
    [MemberData(nameof(SchemaViolations))]
    public async Task Schema_violations_return_400_validation_failed(string field, string value)
    {
        var (owner, space) = await ArrangeAsync();
        var request = Request(space);
        object body = field switch
        {
            "customerName" => request with { CustomerName = value },
            "guest" => request with { Guests = ["Ana", value] },
            _ => new { spaceId = space.Id, date = request.Date },
        };

        await AssertProblemAsync(await Api.PostReservationAsync(SlugOf(owner), body), 400, "validation_failed");
        (await Api.CountReservationsAsync()).Should().Be(0);
    }

    [Theory]
    [InlineData("119876543")]
    [InlineData("119876543210")]
    [InlineData("11 9876a-4321")]
    [InlineData("+5511987654321")]
    public async Task Invalid_phone_returns_400_invalid_phone(string phone)
    {
        var (owner, space) = await ArrangeAsync();

        await AssertProblemAsync(await Api.PostReservationAsync(SlugOf(owner), Request(space, customerPhone: phone)), 400, "invalid_phone");
    }

    [Fact]
    public async Task Phone_is_checked_before_the_slug()
    {
        var (_, space) = await ArrangeAsync();

        await AssertProblemAsync(await Api.PostReservationAsync("nao-existe", Request(space, customerPhone: "123")), 400, "invalid_phone");
    }

    [Fact]
    public async Task Unknown_slug_returns_404_establishment_not_found()
    {
        var (_, space) = await ArrangeAsync();

        await AssertProblemAsync(await Api.PostReservationAsync("nao-existe", Request(space)), 404, "establishment_not_found");
    }

    [Fact]
    public async Task Inactive_space_returns_409_space_unavailable()
    {
        var (owner, space) = await ArrangeAsync(ApiDriver.DefaultSpace() with { IsActive = false });

        await AssertProblemAsync(await Api.PostReservationAsync(SlugOf(owner), Request(space)), 409, "space_unavailable");
    }

    [Fact]
    public async Task Deleted_space_returns_409_space_unavailable()
    {
        var (owner, space) = await ArrangeAsync();
        (await Api.CreateClient(owner.Token).DeleteAsync($"/api/spaces/{space.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        await AssertProblemAsync(await Api.PostReservationAsync(SlugOf(owner), Request(space)), 409, "space_unavailable");
    }

    [Fact]
    public async Task Isolation_space_of_another_establishment_returns_409_space_unavailable()
    {
        var ownerA = await Api.RegisterOwnerAsync();
        var (_, spaceB) = await ArrangeAsync();

        await AssertProblemAsync(await Api.PostReservationAsync(SlugOf(ownerA), Request(spaceB)), 409, "space_unavailable");
        (await Api.CountReservationsAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Space_is_checked_before_the_date()
    {
        var (owner, space) = await ArrangeAsync(ApiDriver.DefaultSpace() with { IsActive = false });

        await AssertProblemAsync(await Api.PostReservationAsync(SlugOf(owner),
            Request(space, Api.TodayInSaoPaulo().AddDays(-1), partySize: 499)), 409, "space_unavailable");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(61)]
    public async Task Date_outside_the_window_returns_400_invalid_reservation_date(int daysFromToday)
    {
        var (owner, space) = await ArrangeAsync(ApiDriver.DefaultSpace() with { Weekdays = AllDays });

        await AssertProblemAsync(await Api.PostReservationAsync(SlugOf(owner),
            Request(space, Api.TodayInSaoPaulo().AddDays(daysFromToday))), 400, "invalid_reservation_date");
    }

    [Fact]
    public async Task Today_at_23_59_in_brasilia_is_accepted()
    {
        // 02:59Z of the next UTC day is still "today" in Sao Paulo.
        var next = Factory.Clock.GetUtcNow().UtcDateTime.Date.AddDays(1);
        Factory.Clock.SetUtcNow(new DateTimeOffset(next.AddHours(2).AddMinutes(59), TimeSpan.Zero));
        var (owner, space) = await ArrangeAsync(ApiDriver.DefaultSpace() with { Weekdays = AllDays });
        var todayInBrasilia = DateOnly.FromDateTime(next).AddDays(-1);

        var response = await Api.PostReservationAsync(SlugOf(owner), Request(space, todayInBrasilia));

        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Disabled_weekday_returns_409_date_not_available()
    {
        var (owner, space) = await ArrangeAsync();

        await AssertProblemAsync(await Api.PostReservationAsync(SlugOf(owner),
            Request(space, Api.Next(DayOfWeek.Thursday), partySize: 499)), 409, "date_not_available");
    }

    [Fact]
    public async Task Party_size_above_capacity_returns_400_party_size_exceeds_capacity()
    {
        var (owner, space) = await ArrangeAsync();

        await AssertProblemAsync(await Api.PostReservationAsync(SlugOf(owner), Request(space, partySize: 13)), 400, "party_size_exceeds_capacity");
    }

    [Fact]
    public async Task Party_size_equal_to_capacity_is_accepted()
    {
        var (owner, space) = await ArrangeAsync();

        (await Api.PlaceReservationAsync(SlugOf(owner), Request(space, partySize: 12))).PartySize.Should().Be(12);
    }

    [Fact]
    public async Task Same_space_and_date_already_reserved_returns_409_space_already_reserved()
    {
        var (owner, space) = await ArrangeAsync();
        await Api.PlaceReservationAsync(SlugOf(owner), Request(space));

        await AssertProblemAsync(await Api.PostReservationAsync(SlugOf(owner), Request(space, customerName: "João")), 409, "space_already_reserved");
        (await Api.CountReservationsAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Cancelled_reservation_frees_the_date()
    {
        var (owner, space) = await ArrangeAsync();
        await Api.InsertReservationAsync(owner.EstablishmentId, space.Id, Api.Next(DayOfWeek.Friday), status: "cancelled");

        (await Api.PostReservationAsync(SlugOf(owner), Request(space))).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    // ------------------------------------------------------------------ concurrency

    [Fact]
    public async Task Concurrent_reservations_of_the_same_space_and_date_give_one_201_and_one_409_never_500()
    {
        var (owner, space) = await ArrangeAsync(ApiDriver.DefaultSpace() with { Weekdays = AllDays });

        for (var round = 0; round < ConcurrentRounds; round++)
        {
            var date = Api.TodayInSaoPaulo().AddDays(round + 1);
            using var clientA = Factory.CreateClient();
            using var clientB = Factory.CreateClient();

            var responses = await Task.WhenAll(
                Api.PostReservationAsync(SlugOf(owner), Request(space, date, customerName: "A"), clientA),
                Api.PostReservationAsync(SlugOf(owner), Request(space, date, customerName: "B"), clientB));

            var bodies = await Task.WhenAll(responses.Select(r => r.Content.ReadAsStringAsync()));
            var summary = $"round {round}: {string.Join(" | ", responses.Select((r, i) => $"{(int)r.StatusCode} {bodies[i]}"))}";
            responses.Select(r => r.StatusCode).Should().NotContain(HttpStatusCode.InternalServerError, summary);
            responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1, summary);
            await AssertProblemAsync(responses.Single(r => r.StatusCode != HttpStatusCode.Created), 409, "space_already_reserved");
        }
    }

    // ------------------------------------------------------------------ code collision

    private sealed class ScriptedReservationCodeGenerator(params string[] codes) : IReservationCodeGenerator
    {
        private readonly Queue<string> _codes = new(codes);
        private readonly object _lock = new();

        public string Generate()
        {
            lock (_lock)
            {
                return _codes.Count > 0 ? _codes.Dequeue() : Domain.Reservations.ReservationCode.Generate();
            }
        }
    }

    [Fact]
    public async Task Code_collision_retries_with_the_next_code()
    {
        var (owner, space) = await ArrangeAsync(ApiDriver.DefaultSpace() with { Weekdays = AllDays });
        await using var host = Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IReservationCodeGenerator>();
            services.AddSingleton<IReservationCodeGenerator>(new ScriptedReservationCodeGenerator("K7P4QZ", "K7P4QZ", "W2X3Y4"));
        }));
        using var client = host.CreateClient();

        var first = await Api.PlaceReservationAsync(SlugOf(owner), Request(space, Api.TodayInSaoPaulo().AddDays(1)), client);
        var second = await Api.PlaceReservationAsync(SlugOf(owner), Request(space, Api.TodayInSaoPaulo().AddDays(2)), client);

        first.Code.Should().Be("K7P4QZ");
        second.Code.Should().Be("W2X3Y4", "K7P4QZ is taken in this establishment");
        (await Api.CountReservationsAsync()).Should().Be(2);
    }

    // ------------------------------------------------------------------ rate limit

    [Fact]
    public async Task Third_post_in_the_window_returns_429_rate_limited()
    {
        var (owner, space) = await ArrangeAsync();
        await using var host = Factory.WithRateLimits(2);
        using var client = host.CreateClient();

        for (var i = 0; i < 2; i++)
        {
            (await Api.PostReservationAsync(SlugOf(owner), Request(space, customerPhone: "123"), client)).StatusCode
                .Should().NotBe(HttpStatusCode.TooManyRequests, "call {0} is within the limit", i + 1);
        }

        var response = await Api.PostReservationAsync(SlugOf(owner), Request(space), client);

        await AssertProblemAsync(response, 429, "rate_limited");
        response.Headers.RetryAfter.Should().NotBeNull();
        response.Headers.RetryAfter!.Delta.Should().NotBeNull();
        response.Headers.RetryAfter.Delta!.Value.Should().BePositive();
    }
}
