using System.Net;
using System.Text;
using EasyMenu.IntegrationTests.Infrastructure;
using FluentAssertions;

namespace EasyMenu.IntegrationTests.Reservations;

/// <summary>Owner agenda and cancellation (002 FR-020..FR-023a, US4). Owner only; tenant isolated.</summary>
public sealed class ReservationsAdminEndpointsTests(EasyMenuApiFactory factory) : IntegrationTestBase(factory)
{
    private static readonly string[] AllDays = ["sunday", "monday", "tuesday", "wednesday", "thursday", "friday", "saturday"];

    private static string SlugOf(RegisteredOwner owner) => owner.Response.User.Establishment.Slug;

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd");

    private static async Task AssertProblemAsync(HttpResponseMessage response, int status, string code)
    {
        var problem = await ApiDriver.ReadProblemAsync(response);
        problem.Status.Should().Be(status, problem.RawBody);
        problem.MediaType.Should().Be("application/problem+json");
        problem.Code.Should().Be(code);
    }

    private async Task<(RegisteredOwner Owner, SpaceDto Space)> ArrangeAsync(long priceCents = 50_000)
    {
        var owner = await Api.RegisterOwnerAsync();
        var space = await Api.CreateSpaceAsync(owner.Token, ApiDriver.DefaultSpace() with { PriceCents = priceCents, Weekdays = AllDays });
        return (owner, space);
    }

    /// <summary>Public POST (realistic data: snapshot, phone, createdAt) and the id as the owner sees it.</summary>
    private async Task<AdminReservationDto> ReserveAsync(RegisteredOwner owner, SpaceDto space, DateOnly date, string name = "Maria")
    {
        var placed = await Api.PlaceReservationAsync(SlugOf(owner), new PlaceReservationRequest(space.Id, date, ["Ana", "Bia", "Caio"], name, "(11) 98765-4321"));
        var id = await Api.ReservationIdByTokenAsync(placed.PublicToken);
        return (await Api.ListReservationsAsync(owner.Token, $"?from={Iso(date)}&to={Iso(date)}")).Items.Single(r => r.Id == id);
    }

    // ------------------------------------------------------------------ agenda

    [Fact]
    public async Task Without_from_the_agenda_starts_today_and_hides_past_reservations()
    {
        var (owner, space) = await ArrangeAsync();
        var today = Api.TodayInSaoPaulo();
        await Api.InsertReservationAsync(owner.EstablishmentId, space.Id, today.AddDays(-1));
        var todays = await ReserveAsync(owner, space, today);
        var later = await ReserveAsync(owner, space, today.AddDays(3));

        var page = await Api.ListReservationsAsync(owner.Token);

        page.Items.Select(r => r.Id).Should().Equal(todays.Id, later.Id);
        page.TotalCount.Should().Be(2);
        page.Page.Should().Be(1);
        page.PageSize.Should().Be(50);
    }

    [Fact]
    public async Task Agenda_is_ordered_by_date_then_creation()
    {
        var (owner, spaceA) = await ArrangeAsync();
        var spaceB = await Api.CreateSpaceAsync(owner.Token, ApiDriver.DefaultSpace("Terraço") with { Weekdays = AllDays });
        var today = Api.TodayInSaoPaulo();
        var later = await ReserveAsync(owner, spaceA, today.AddDays(5));
        Factory.Clock.Advance(TimeSpan.FromMinutes(1));
        var firstOfDay2 = await ReserveAsync(owner, spaceA, today.AddDays(2));
        Factory.Clock.Advance(TimeSpan.FromMinutes(1));
        var secondOfDay2 = await ReserveAsync(owner, spaceB, today.AddDays(2));

        var page = await Api.ListReservationsAsync(owner.Token);

        page.Items.Select(r => r.Id).Should().Equal(firstOfDay2.Id, secondOfDay2.Id, later.Id);
    }

    [Fact]
    public async Task Filters_from_to_space_and_status_combine()
    {
        var (owner, spaceA) = await ArrangeAsync();
        var spaceB = await Api.CreateSpaceAsync(owner.Token, ApiDriver.DefaultSpace("Terraço") with { Weekdays = AllDays });
        var today = Api.TodayInSaoPaulo();
        var past = await Api.InsertReservationAsync(owner.EstablishmentId, spaceA.Id, today.AddDays(-3));
        var a1 = await ReserveAsync(owner, spaceA, today.AddDays(1));
        var b1 = await ReserveAsync(owner, spaceB, today.AddDays(1));
        var a10 = await ReserveAsync(owner, spaceA, today.AddDays(10));
        (await Api.PutCancelReservationAsync(owner.Token, a10.Id, "Chuva")).StatusCode.Should().Be(HttpStatusCode.OK);

        var withPast = await Api.ListReservationsAsync(owner.Token, $"?from={Iso(today.AddDays(-5))}&to={Iso(today.AddDays(1))}");
        var onlyA = await Api.ListReservationsAsync(owner.Token, $"?spaceId={spaceA.Id}");
        var cancelled = await Api.ListReservationsAsync(owner.Token, "?status=cancelled");
        var confirmedB = await Api.ListReservationsAsync(owner.Token, $"?spaceId={spaceB.Id}&status=confirmed");

        withPast.Items.Select(r => r.Id).Should().Equal(past, a1.Id, b1.Id);
        onlyA.Items.Select(r => r.Id).Should().Equal(a1.Id, a10.Id);
        cancelled.Items.Select(r => r.Id).Should().Equal(a10.Id);
        confirmedB.Items.Select(r => r.Id).Should().Equal(b1.Id);
    }

    [Fact]
    public async Task To_before_from_returns_400_validation_failed()
    {
        var (owner, _) = await ArrangeAsync();
        var today = Api.TodayInSaoPaulo();

        await AssertProblemAsync(await Api.GetReservationsResponseAsync(owner.Token, $"?from={Iso(today.AddDays(5))}&to={Iso(today)}"),
            400, "validation_failed");
    }

    [Theory]
    [InlineData("?pageSize=201")]
    [InlineData("?pageSize=0")]
    [InlineData("?page=0")]
    [InlineData("?status=pending")]
    public async Task Invalid_query_returns_400_validation_failed(string query)
    {
        var (owner, _) = await ArrangeAsync();

        await AssertProblemAsync(await Api.GetReservationsResponseAsync(owner.Token, query), 400, "validation_failed");
    }

    [Fact]
    public async Task Paging_returns_the_slice_and_the_total_count()
    {
        var (owner, space) = await ArrangeAsync();
        var today = Api.TodayInSaoPaulo();
        var ids = new List<Guid>();
        for (var i = 0; i < 5; i++)
        {
            ids.Add((await ReserveAsync(owner, space, today.AddDays(i))).Id);
        }

        var second = await Api.ListReservationsAsync(owner.Token, "?page=2&pageSize=2");
        var maxPage = await Api.ListReservationsAsync(owner.Token, "?pageSize=200");

        second.Should().BeEquivalentTo(new { Page = 2, PageSize = 2, TotalCount = 5 });
        second.Items.Select(r => r.Id).Should().Equal(ids[2], ids[3]);
        maxPage.Items.Should().HaveCount(5);
    }

    [Fact]
    public async Task Agenda_has_the_full_phone_as_digits_and_the_snapshot()
    {
        var (owner, space) = await ArrangeAsync();
        var date = Api.TodayInSaoPaulo().AddDays(2);

        var reservation = await ReserveAsync(owner, space, date, name: "  Maria  ");

        reservation.CustomerPhone.Should().Be("11987654321");
        reservation.CustomerName.Should().Be("Maria");
        reservation.Status.Should().Be("confirmed");
        reservation.Date.Should().Be(date);
        reservation.SpaceId.Should().Be(space.Id);
        reservation.SpaceName.Should().Be("Camarote 1");
        reservation.PriceCents.Should().Be(50_000);
        reservation.Code.Should().MatchRegex("^[2-9A-HJKMNP-Z]{6}$");
        reservation.RefundedCents.Should().BeNull();
        reservation.CancelledAt.Should().BeNull();
    }

    [Fact]
    public async Task Kitchen_gets_403_and_anonymous_401_on_the_agenda()
    {
        var (owner, _) = await ArrangeAsync();
        var kitchenToken = await Api.CreateKitchenTokenAsync(owner.EstablishmentId);

        await AssertProblemAsync(await Api.GetReservationsResponseAsync(kitchenToken), 403, "forbidden");
        (await Api.GetReservationsResponseAsync(null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Isolation_agenda_of_b_does_not_include_reservations_of_a()
    {
        var (ownerA, spaceA) = await ArrangeAsync();
        var (ownerB, spaceB) = await ArrangeAsync();
        var today = Api.TodayInSaoPaulo();
        await ReserveAsync(ownerA, spaceA, today.AddDays(1));
        var reservationB = await ReserveAsync(ownerB, spaceB, today.AddDays(1));

        var agendaB = await Api.ListReservationsAsync(ownerB.Token, $"?from={Iso(today.AddDays(-30))}");

        agendaB.Items.Should().ContainSingle().Which.Id.Should().Be(reservationB.Id);
        agendaB.TotalCount.Should().Be(1);
        (await Api.ListReservationsAsync(ownerB.Token, $"?spaceId={spaceA.Id}")).Items.Should().BeEmpty();
    }

    // ------------------------------------------------------------------ cancel

    [Fact]
    public async Task Cancel_returns_200_with_refund_and_trimmed_reason()
    {
        var (owner, space) = await ArrangeAsync();
        var reservation = await ReserveAsync(owner, space, Api.TodayInSaoPaulo().AddDays(2));

        var response = await Api.PutCancelReservationAsync(owner.Token, reservation.Id, "  Evento cancelado  ");

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var cancelled = await ApiDriver.ReadSuccessAsync<AdminReservationDto>(response, "cancel");
        cancelled.Id.Should().Be(reservation.Id);
        cancelled.Status.Should().Be("cancelled");
        cancelled.RefundedCents.Should().Be(50_000);
        cancelled.CancellationReason.Should().Be("Evento cancelado");
        cancelled.CancelledAt.Should().BeCloseTo(Factory.Clock.GetUtcNow(), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Cancelling_a_free_reservation_has_no_refund()
    {
        var (owner, space) = await ArrangeAsync(priceCents: 0);
        var reservation = await ReserveAsync(owner, space, Api.TodayInSaoPaulo().AddDays(2));

        var cancelled = await ApiDriver.ReadSuccessAsync<AdminReservationDto>(
            await Api.PutCancelReservationAsync(owner.Token, reservation.Id, "Chuva"), "cancel");

        cancelled.RefundedCents.Should().BeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Blank_reason_returns_400_cancellation_reason_required(string reason)
    {
        var (owner, space) = await ArrangeAsync();
        var reservation = await ReserveAsync(owner, space, Api.TodayInSaoPaulo().AddDays(2));

        await AssertProblemAsync(await Api.PutCancelReservationAsync(owner.Token, reservation.Id, reason), 400, "cancellation_reason_required");
        (await Api.ListReservationsAsync(owner.Token)).Items.Single().Status.Should().Be("confirmed");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{}")]
    [InlineData("long")]
    public async Task Missing_body_missing_reason_or_reason_above_200_returns_400_validation_failed(string? body)
    {
        var (owner, space) = await ArrangeAsync();
        var reservation = await ReserveAsync(owner, space, Api.TodayInSaoPaulo().AddDays(2));
        HttpContent? content = body switch
        {
            null => null,
            "long" => new StringContent($$"""{ "reason": "{{new string('r', 201)}}" }""", Encoding.UTF8, "application/json"),
            _ => new StringContent(body, Encoding.UTF8, "application/json"),
        };

        await AssertProblemAsync(await Api.PutCancelReservationRawAsync(owner.Token, reservation.Id, content), 400, "validation_failed");
    }

    [Fact]
    public async Task Cancelling_twice_returns_409_reservation_already_cancelled()
    {
        var (owner, space) = await ArrangeAsync();
        var reservation = await ReserveAsync(owner, space, Api.TodayInSaoPaulo().AddDays(2));
        (await Api.PutCancelReservationAsync(owner.Token, reservation.Id, "Chuva")).StatusCode.Should().Be(HttpStatusCode.OK);

        await AssertProblemAsync(await Api.PutCancelReservationAsync(owner.Token, reservation.Id, "De novo"), 409, "reservation_already_cancelled");
        (await Api.ListReservationsAsync(owner.Token)).Items.Single().CancellationReason.Should().Be("Chuva");
    }

    [Fact]
    public async Task Already_cancelled_is_checked_before_the_reason()
    {
        var (owner, space) = await ArrangeAsync();
        var reservation = await ReserveAsync(owner, space, Api.TodayInSaoPaulo().AddDays(2));
        await Api.PutCancelReservationAsync(owner.Token, reservation.Id, "Chuva");

        await AssertProblemAsync(await Api.PutCancelReservationAsync(owner.Token, reservation.Id, "  "), 409, "reservation_already_cancelled");
    }

    [Fact]
    public async Task Concurrent_cancellations_give_one_200_and_one_409()
    {
        var (owner, space) = await ArrangeAsync();
        var reservation = await ReserveAsync(owner, space, Api.TodayInSaoPaulo().AddDays(2));

        var responses = await Task.WhenAll(
            Api.PutCancelReservationAsync(owner.Token, reservation.Id, "Primeiro"),
            Api.PutCancelReservationAsync(owner.Token, reservation.Id, "Segundo"));

        var bodies = await Task.WhenAll(responses.Select(r => r.Content.ReadAsStringAsync()));
        var summary = string.Join(" | ", responses.Select((r, i) => $"{(int)r.StatusCode} {bodies[i]}"));
        responses.Select(r => r.StatusCode).Should().NotContain(HttpStatusCode.InternalServerError, summary);
        responses.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(1, summary);
        await AssertProblemAsync(responses.Single(r => r.StatusCode != HttpStatusCode.OK), 409, "reservation_already_cancelled");
    }

    [Fact]
    public async Task Cancelling_frees_the_date_for_a_new_reservation()
    {
        var (owner, space) = await ArrangeAsync();
        var date = Api.TodayInSaoPaulo().AddDays(2);
        var reservation = await ReserveAsync(owner, space, date);
        (await Api.GetAvailabilityAsync(SlugOf(owner), space.Id)).AvailableDates.Should().NotContain(date);

        (await Api.PutCancelReservationAsync(owner.Token, reservation.Id, "Chuva")).StatusCode.Should().Be(HttpStatusCode.OK);

        (await Api.GetAvailabilityAsync(SlugOf(owner), space.Id)).AvailableDates.Should().Contain(date);
        (await Api.PostReservationAsync(SlugOf(owner), new PlaceReservationRequest(space.Id, date, ["Ana"], "João", "11912345678")))
            .StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Unknown_reservation_returns_404_not_found()
    {
        var (owner, _) = await ArrangeAsync();

        await AssertProblemAsync(await Api.PutCancelReservationAsync(owner.Token, Guid.NewGuid(), "Chuva"), 404, "not_found");
    }

    [Fact]
    public async Task Kitchen_gets_403_and_anonymous_401_on_cancel()
    {
        var (owner, space) = await ArrangeAsync();
        var reservation = await ReserveAsync(owner, space, Api.TodayInSaoPaulo().AddDays(2));
        var kitchenToken = await Api.CreateKitchenTokenAsync(owner.EstablishmentId);

        await AssertProblemAsync(await Api.PutCancelReservationAsync(kitchenToken, reservation.Id, "Chuva"), 403, "forbidden");
        (await Api.PutCancelReservationAsync(null, reservation.Id, "Chuva")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await Api.ListReservationsAsync(owner.Token)).Items.Single().Status.Should().Be("confirmed");
    }

    [Fact]
    public async Task Isolation_b_cancelling_a_reservation_of_a_returns_404()
    {
        var (ownerA, spaceA) = await ArrangeAsync();
        var ownerB = await Api.RegisterOwnerAsync();
        var reservationA = await ReserveAsync(ownerA, spaceA, Api.TodayInSaoPaulo().AddDays(2));

        await AssertProblemAsync(await Api.PutCancelReservationAsync(ownerB.Token, reservationA.Id, "Chuva"), 404, "not_found");
        (await Api.ListReservationsAsync(ownerA.Token)).Items.Single().Status.Should().Be("confirmed");
    }
}
