using System.Net;
using System.Net.Http.Json;
using EasyMenu.IntegrationTests.Infrastructure;
using FluentAssertions;

namespace EasyMenu.IntegrationTests.PublicReservations;

/// <summary>GET /api/public/reservations/{publicToken} (002 FR-015..FR-017, SC-005 snapshot, FR-010b phone). Anonymous.</summary>
public sealed class PublicReservationEndpointTests(EasyMenuApiFactory factory) : IntegrationTestBase(factory)
{
    private static string SlugOf(RegisteredOwner owner) => owner.Response.User.Establishment.Slug;

    private async Task<(RegisteredOwner Owner, SpaceDto Space, PublicReservationDto Placed)> ArrangeAsync()
    {
        var owner = await Api.RegisterOwnerAsync();
        var space = await Api.CreateSpaceAsync(owner.Token);
        var placed = await Api.PlaceReservationAsync(SlugOf(owner),
            new PlaceReservationRequest(space.Id, Api.Next(DayOfWeek.Friday), ["G1", "G2", "G3", "G4", "G5", "G6", "G7"], "Maria", "(11) 98765-4321"));
        return (owner, space, placed);
    }

    private async Task<PublicReservationDto> GetAsync(string publicToken) =>
        await ApiDriver.ReadSuccessAsync<PublicReservationDto>(await Api.GetPublicReservationResponseAsync(publicToken), "public reservation");

    private static async Task AssertProblemAsync(HttpResponseMessage response, int status, string code)
    {
        var problem = await ApiDriver.ReadProblemAsync(response);
        problem.Status.Should().Be(status, problem.RawBody);
        problem.MediaType.Should().Be("application/problem+json");
        problem.Code.Should().Be(code);
    }

    [Fact]
    public async Task Returns_every_field_with_only_the_last_four_phone_digits()
    {
        var (owner, _, placed) = await ArrangeAsync();

        var response = await Api.GetPublicReservationResponseAsync(placed.PublicToken);
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, body);
        var reservation = await ApiDriver.ReadSuccessAsync<PublicReservationDto>(response, "reservation");
        reservation.Should().BeEquivalentTo(placed, options => options.Using<DateTimeOffset>(
            ctx => ctx.Subject.Should().BeCloseTo(ctx.Expectation, TimeSpan.FromMilliseconds(1))).WhenTypeIs<DateTimeOffset>());
        reservation.Status.Should().Be("confirmed");
        reservation.SpaceName.Should().Be("Camarote 1");
        reservation.PriceCents.Should().Be(50_000);
        reservation.PartySize.Should().Be(8);
        reservation.CustomerName.Should().Be("Maria");
        reservation.CustomerPhoneLast4.Should().Be("4321");
        reservation.Establishment.Should().Be(new PublicEstablishmentDto(owner.Response.User.Establishment.Name, SlugOf(owner)));
        body.Should().NotContain("98765").And.NotContain("11987654321");
    }

    [Fact]
    public async Task Snapshot_keeps_name_and_price_after_rename_price_change_and_removal_of_the_space()
    {
        var (owner, space, placed) = await ArrangeAsync();
        var before = await GetAsync(placed.PublicToken);
        (await Api.CreateClient(owner.Token).PutAsJsonAsync($"/api/spaces/{space.Id}",
            ApiDriver.DefaultSpace("Camarote Premium") with { PriceCents = 99_000, IsActive = false }, ApiDriver.Json))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        // The API refuses to remove a space with a future reservation (409), so the removal is simulated in SQL.
        await Api.ExecuteSqlAsync($"UPDATE spaces SET deleted_at = {DateTimeOffset.UtcNow} WHERE id = {space.Id}");

        var after = await GetAsync(placed.PublicToken);

        after.Should().BeEquivalentTo(before, "the reservation keeps the space name and price of the confirmation (SC-005)");
        after.SpaceName.Should().Be("Camarote 1");
        after.PriceCents.Should().Be(50_000);
    }

    [Fact]
    public async Task Invented_token_returns_404_reservation_not_found()
    {
        await AssertProblemAsync(await Api.GetPublicReservationResponseAsync(new string('A', 43)), 404, "reservation_not_found");
    }

    [Fact]
    public async Task Reservation_code_used_as_token_returns_404_reservation_not_found()
    {
        var (_, _, placed) = await ArrangeAsync();

        await AssertProblemAsync(await Api.GetPublicReservationResponseAsync(placed.Code), 404, "reservation_not_found");
    }

    [Fact]
    public async Task Order_token_is_not_a_reservation_token()
    {
        var owner = await Api.RegisterOwnerAsync();
        var menu = await Api.CreateMenuAsync(owner.Token);
        var order = await Api.PlaceOrderAsync(SlugOf(owner), null, new PlaceOrderLine(menu.Batata.Id, 1));

        await AssertProblemAsync(await Api.GetPublicReservationResponseAsync(order.PublicToken), 404, "reservation_not_found");
    }

    [Fact]
    public async Task Each_token_opens_only_its_own_reservation()
    {
        var (_, _, first) = await ArrangeAsync();
        var (_, _, second) = await ArrangeAsync();

        first.PublicToken.Should().NotBe(second.PublicToken);
        (await GetAsync(first.PublicToken)).Code.Should().Be(first.Code);
        (await GetAsync(second.PublicToken)).Code.Should().Be(second.Code);
    }
}
