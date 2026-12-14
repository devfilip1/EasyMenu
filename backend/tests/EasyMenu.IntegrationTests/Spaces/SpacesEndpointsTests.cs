using System.Net;
using System.Net.Http.Json;
using EasyMenu.IntegrationTests.Infrastructure;
using FluentAssertions;

namespace EasyMenu.IntegrationTests.Spaces;

/// <summary>/api/spaces (002 FR-001..FR-005, US1). Owner only; tenant isolated.</summary>
public sealed class SpacesEndpointsTests(EasyMenuApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Route = "/api/spaces";

    private static async Task AssertProblemAsync(HttpResponseMessage response, int status, string code)
    {
        var problem = await ApiDriver.ReadProblemAsync(response);
        problem.Status.Should().Be(status, problem.RawBody);
        problem.MediaType.Should().Be("application/problem+json");
        problem.Code.Should().Be(code);
    }

    // ------------------------------------------------------------------ create

    [Fact]
    public async Task Create_returns_201_with_every_field()
    {
        var owner = await Api.RegisterOwnerAsync();

        var response = await Api.PostSpaceAsync(owner.Token,
            new SpaceRequest("  Camarote 1  ", "  Vista para o palco  ", 12, 50_000, true, ["saturday", "friday"]));

        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var space = await ApiDriver.ReadSuccessAsync<SpaceDto>(response, "create");
        space.Id.Should().NotBe(Guid.Empty);
        space.Name.Should().Be("Camarote 1");
        space.Description.Should().Be("Vista para o palco");
        space.PhotoUrl.Should().BeNull();
        space.Capacity.Should().Be(12);
        space.PriceCents.Should().Be(50_000);
        space.IsActive.Should().BeTrue();
        space.Weekdays.Should().BeEquivalentTo(["friday", "saturday"]);
    }

    [Fact]
    public async Task Free_space_with_price_zero_is_accepted()
    {
        var owner = await Api.RegisterOwnerAsync();

        var space = await Api.CreateSpaceAsync(owner.Token,
            new SpaceRequest("Mesa VIP", null, 6, 0, true, ["sunday", "monday", "tuesday", "wednesday", "thursday", "friday", "saturday"]));

        space.PriceCents.Should().Be(0);
        space.Weekdays.Should().HaveCount(7);
    }

    // ------------------------------------------------------------------ read

    [Fact]
    public async Task List_is_ordered_by_name_includes_inactive_and_excludes_deleted()
    {
        var owner = await Api.RegisterOwnerAsync();
        var client = Api.CreateClient(owner.Token);
        var terraco = await Api.CreateSpaceAsync(owner.Token, ApiDriver.DefaultSpace("Terraço"));
        var camarote = await Api.CreateSpaceAsync(owner.Token, ApiDriver.DefaultSpace("Camarote 1"));
        var inactive = await Api.CreateSpaceAsync(owner.Token, ApiDriver.DefaultSpace("Mesa VIP") with { IsActive = false });
        var removed = await Api.CreateSpaceAsync(owner.Token, ApiDriver.DefaultSpace("Área externa"));
        (await client.DeleteAsync($"{Route}/{removed.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var list = await Api.ListSpacesAsync(owner.Token);

        list.Select(s => s.Id).Should().Equal(camarote.Id, inactive.Id, terraco.Id);
        list.Single(s => s.Id == inactive.Id).IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task Get_by_id_returns_the_space()
    {
        var owner = await Api.RegisterOwnerAsync();
        var space = await Api.CreateSpaceAsync(owner.Token);

        var response = await Api.CreateClient(owner.Token).GetAsync($"{Route}/{space.Id}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiDriver.ReadSuccessAsync<SpaceDto>(response, "get")).Should().BeEquivalentTo(space);
    }

    [Fact]
    public async Task Get_of_unknown_or_deleted_space_returns_404()
    {
        var owner = await Api.RegisterOwnerAsync();
        var client = Api.CreateClient(owner.Token);
        var removed = await Api.CreateSpaceAsync(owner.Token);
        await client.DeleteAsync($"{Route}/{removed.Id}");

        await AssertProblemAsync(await client.GetAsync($"{Route}/{Guid.NewGuid()}"), 404, "not_found");
        await AssertProblemAsync(await client.GetAsync($"{Route}/{removed.Id}"), 404, "not_found");
    }

    // ------------------------------------------------------------------ update

    [Fact]
    public async Task Put_updates_every_field_including_active_and_weekdays()
    {
        var owner = await Api.RegisterOwnerAsync();
        var client = Api.CreateClient(owner.Token);
        var space = await Api.CreateSpaceAsync(owner.Token);

        var response = await client.PutAsJsonAsync($"{Route}/{space.Id}",
            new SpaceRequest("Camarote Premium", null, 20, 0, false, ["monday"]), ApiDriver.Json);

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var updated = await ApiDriver.ReadSuccessAsync<SpaceDto>(response, "update");
        updated.Should().BeEquivalentTo(new SpaceDto(space.Id, "Camarote Premium", null, null, 20, 0, false, ["monday"]));
        (await ApiDriver.ReadSuccessAsync<SpaceDto>(await client.GetAsync($"{Route}/{space.Id}"), "get")).Should().BeEquivalentTo(updated);
    }

    [Fact]
    public async Task Guest_list_is_on_by_default_and_can_be_turned_off_and_shown_publicly()
    {
        var owner = await Api.RegisterOwnerAsync();
        var client = Api.CreateClient(owner.Token);
        var body = new { name = "Mesa", capacity = 4, priceCents = 0, isActive = true, weekdays = new[] { "friday" } };

        var created = await ApiDriver.ReadSuccessAsync<SpaceDto>(await client.PostAsJsonAsync(Route, body, ApiDriver.Json), "create");
        created.GuestListEnabled.Should().BeTrue("omitted means on");

        var updated = await ApiDriver.ReadSuccessAsync<SpaceDto>(await client.PutAsJsonAsync($"{Route}/{created.Id}",
            new SpaceRequest("Mesa", null, 4, 0, true, ["friday"], GuestListEnabled: false), ApiDriver.Json), "update");

        updated.GuestListEnabled.Should().BeFalse();
        (await Api.GetPublicSpacesAsync(owner.Response.User.Establishment.Slug)).Spaces.Should().ContainSingle()
            .Which.GuestListEnabled.Should().BeFalse();
    }

    [Fact]
    public async Task Editing_a_space_does_not_change_its_reservations()
    {
        var owner = await Api.RegisterOwnerAsync();
        var space = await Api.CreateSpaceAsync(owner.Token);
        var reservation = await Api.InsertReservationAsync(owner.EstablishmentId, space.Id, Api.TodayInSaoPaulo().AddDays(3),
            spaceName: "Camarote 1", priceCents: 50_000);

        (await Api.CreateClient(owner.Token).PutAsJsonAsync($"{Route}/{space.Id}",
            new SpaceRequest("Camarote Premium", null, 20, 90_000, false, ["monday"]), ApiDriver.Json)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await Api.ReadReservationColumnAsync<string>(reservation, "space_name_snapshot")).Should().Be("Camarote 1");
        (await Api.ReadReservationColumnAsync<long>(reservation, "price_cents")).Should().Be(50_000);
        (await Api.ReadReservationColumnAsync<string>(reservation, "status")).Should().Be("confirmed", "FR-004: edits never touch reservations");
    }

    // ------------------------------------------------------------------ validation

    public static TheoryData<string, string> InvalidRequests => new()
    {
        { """{ "name": "", "capacity": 12, "priceCents": 0, "isActive": true, "weekdays": ["friday"] }""", "name" },
        { """{ "name": "   ", "capacity": 12, "priceCents": 0, "isActive": true, "weekdays": ["friday"] }""", "name" },
        { $$"""{ "name": "{{new string('x', 81)}}", "capacity": 12, "priceCents": 0, "isActive": true, "weekdays": ["friday"] }""", "name" },
        { """{ "name": "Camarote", "capacity": 0, "priceCents": 0, "isActive": true, "weekdays": ["friday"] }""", "capacity" },
        { """{ "name": "Camarote", "capacity": 501, "priceCents": 0, "isActive": true, "weekdays": ["friday"] }""", "capacity" },
        { """{ "name": "Camarote", "capacity": 12, "priceCents": -1, "isActive": true, "weekdays": ["friday"] }""", "priceCents" },
        { """{ "name": "Camarote", "capacity": 12, "priceCents": 0, "isActive": true, "weekdays": [] }""", "weekdays" },
        { """{ "name": "Camarote", "capacity": 12, "priceCents": 0, "isActive": true, "weekdays": ["friday", "friday"] }""", "weekdays" },
        { """{ "name": "Camarote", "capacity": 12, "priceCents": 0, "isActive": true, "weekdays": ["funday"] }""", "" },
    };

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public async Task Invalid_request_returns_400_validation_failed_on_create_and_update(string json, string field)
    {
        var owner = await Api.RegisterOwnerAsync();
        var client = Api.CreateClient(owner.Token);
        var space = await Api.CreateSpaceAsync(owner.Token);

        var create = await ApiDriver.ReadProblemAsync(await client.PostAsync(Route, new StringContent(json, System.Text.Encoding.UTF8, "application/json")));
        var update = await ApiDriver.ReadProblemAsync(await client.PutAsync($"{Route}/{space.Id}", new StringContent(json, System.Text.Encoding.UTF8, "application/json")));

        foreach (var problem in new[] { create, update })
        {
            problem.Status.Should().Be(400, problem.RawBody);
            problem.Code.Should().Be("validation_failed");
            if (field.Length > 0)
            {
                problem.Errors.Should().ContainKey(field, problem.RawBody);
            }
        }

        (await Api.ListSpacesAsync(owner.Token)).Should().ContainSingle().Which.Should().BeEquivalentTo(space, "nothing was created or changed");
    }

    // ------------------------------------------------------------------ delete

    [Fact]
    public async Task Delete_without_reservations_returns_204_and_hides_the_space()
    {
        var owner = await Api.RegisterOwnerAsync();
        var space = await Api.CreateSpaceAsync(owner.Token);

        var response = await Api.CreateClient(owner.Token).DeleteAsync($"{Route}/{space.Id}");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        (await Api.ListSpacesAsync(owner.Token)).Should().BeEmpty();
    }

    [Fact]
    public async Task Delete_with_only_past_or_cancelled_reservations_returns_204()
    {
        var owner = await Api.RegisterOwnerAsync();
        var space = await Api.CreateSpaceAsync(owner.Token);
        var today = Api.TodayInSaoPaulo();
        await Api.InsertReservationAsync(owner.EstablishmentId, space.Id, today.AddDays(-1));
        await Api.InsertReservationAsync(owner.EstablishmentId, space.Id, today.AddDays(5), status: "cancelled");

        (await Api.CreateClient(owner.Token).DeleteAsync($"{Route}/{space.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Api.ListSpacesAsync(owner.Token)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    public async Task Delete_with_a_confirmed_reservation_today_or_later_returns_409(int daysFromToday)
    {
        var owner = await Api.RegisterOwnerAsync();
        var space = await Api.CreateSpaceAsync(owner.Token);
        await Api.InsertReservationAsync(owner.EstablishmentId, space.Id, Api.TodayInSaoPaulo().AddDays(daysFromToday));

        await AssertProblemAsync(await Api.CreateClient(owner.Token).DeleteAsync($"{Route}/{space.Id}"), 409, "space_has_future_reservations");
        (await Api.ListSpacesAsync(owner.Token)).Should().ContainSingle().Which.Id.Should().Be(space.Id);
    }

    [Fact]
    public async Task Today_follows_the_sao_paulo_calendar_of_the_fake_clock()
    {
        var owner = await Api.RegisterOwnerAsync();
        var space = await Api.CreateSpaceAsync(owner.Token);
        await Api.InsertReservationAsync(owner.EstablishmentId, space.Id, Api.TodayInSaoPaulo());

        // Two days later the reservation is in the past: the space may be removed.
        Factory.Clock.Advance(TimeSpan.FromDays(2));
        var token = (await Api.LoginAsync(owner.Email, owner.Password)).AccessToken; // the 8 h token expired meanwhile

        (await Api.CreateClient(token).DeleteAsync($"{Route}/{space.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    // ------------------------------------------------------------------ roles

    public static TheoryData<string, string> Operations => new()
    {
        { "GET", Route },
        { "POST", Route },
        { "GET", $"{Route}/{{id}}" },
        { "PUT", $"{Route}/{{id}}" },
        { "DELETE", $"{Route}/{{id}}" },
    };

    private static HttpRequestMessage Request(string method, string route, Guid id)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), route.Replace("{id}", id.ToString()));
        if (method is "POST" or "PUT")
        {
            request.Content = JsonContent.Create(ApiDriver.DefaultSpace("Intruso"), options: ApiDriver.Json);
        }

        return request;
    }

    [Theory]
    [MemberData(nameof(Operations))]
    public async Task Kitchen_gets_403_forbidden(string method, string route)
    {
        var owner = await Api.RegisterOwnerAsync();
        var space = await Api.CreateSpaceAsync(owner.Token);
        var kitchen = Api.CreateClient(await Api.CreateKitchenTokenAsync(owner.EstablishmentId));

        await AssertProblemAsync(await kitchen.SendAsync(Request(method, route, space.Id)), 403, "forbidden");
        (await Api.ListSpacesAsync(owner.Token)).Should().ContainSingle().Which.Should().BeEquivalentTo(space);
    }

    [Theory]
    [MemberData(nameof(Operations))]
    public async Task Anonymous_gets_401(string method, string route)
    {
        var owner = await Api.RegisterOwnerAsync();
        var space = await Api.CreateSpaceAsync(owner.Token);

        (await Client.SendAsync(Request(method, route, space.Id))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ------------------------------------------------------------------ isolation

    [Theory]
    [InlineData("GET")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task Isolation_b_on_a_space_of_a_returns_404_and_changes_nothing(string method)
    {
        var ownerA = await Api.RegisterOwnerAsync();
        var ownerB = await Api.RegisterOwnerAsync();
        var spaceA = await Api.CreateSpaceAsync(ownerA.Token);

        await AssertProblemAsync(await Api.CreateClient(ownerB.Token).SendAsync(Request(method, $"{Route}/{{id}}", spaceA.Id)), 404, "not_found");
        (await Api.ListSpacesAsync(ownerA.Token)).Should().ContainSingle().Which.Should().BeEquivalentTo(spaceA);
    }

    [Fact]
    public async Task Isolation_list_of_b_does_not_include_spaces_of_a()
    {
        var ownerA = await Api.RegisterOwnerAsync();
        var ownerB = await Api.RegisterOwnerAsync();
        await Api.CreateSpaceAsync(ownerA.Token, ApiDriver.DefaultSpace("Camarote A"));
        var spaceB = await Api.CreateSpaceAsync(ownerB.Token, ApiDriver.DefaultSpace("Camarote B"));

        (await Api.ListSpacesAsync(ownerB.Token)).Should().ContainSingle().Which.Id.Should().Be(spaceB.Id);
    }
}
