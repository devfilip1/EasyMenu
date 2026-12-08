using System.Net;
using System.Text.Json;
using EasyMenu.IntegrationTests.Infrastructure;
using FluentAssertions;

namespace EasyMenu.IntegrationTests.PublicReservations;

/// <summary>
/// Anonymous GET …/spaces and …/spaces/{spaceId}/availability (002 FR-006..FR-009, research R1 and R10).
/// </summary>
public sealed class PublicSpacesEndpointsTests(EasyMenuApiFactory factory) : IntegrationTestBase(factory)
{
    private static readonly string[] AllDays = ["sunday", "monday", "tuesday", "wednesday", "thursday", "friday", "saturday"];

    private static string SlugOf(RegisteredOwner owner) => owner.Response.User.Establishment.Slug;

    private static async Task AssertProblemAsync(HttpResponseMessage response, int status, string code)
    {
        var problem = await ApiDriver.ReadProblemAsync(response);
        problem.Status.Should().Be(status, problem.RawBody);
        problem.MediaType.Should().Be("application/problem+json");
        problem.Code.Should().Be(code);
    }

    // ------------------------------------------------------------------ list

    [Fact]
    public async Task Anonymous_list_has_only_active_non_deleted_spaces_ordered_by_name()
    {
        var owner = await Api.RegisterOwnerAsync();
        var terraco = await Api.CreateSpaceAsync(owner.Token, ApiDriver.DefaultSpace("Terraço"));
        var camarote = await Api.CreateSpaceAsync(owner.Token, ApiDriver.DefaultSpace("Camarote 1"));
        await Api.CreateSpaceAsync(owner.Token, ApiDriver.DefaultSpace("Mesa VIP") with { IsActive = false });
        var removed = await Api.CreateSpaceAsync(owner.Token, ApiDriver.DefaultSpace("Área externa"));
        (await Api.CreateClient(owner.Token).DeleteAsync($"/api/spaces/{removed.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var response = await Api.GetPublicSpacesResponseAsync(SlugOf(owner));

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var list = await ApiDriver.ReadSuccessAsync<PublicSpaceListDto>(response, "public spaces");
        list.Establishment.Should().Be(new PublicEstablishmentDto(owner.Response.User.Establishment.Name, SlugOf(owner)));
        list.Spaces.Select(s => s.Id).Should().Equal(camarote.Id, terraco.Id);
        list.Spaces[0].Should().BeEquivalentTo(new PublicSpaceDto(
            camarote.Id, "Camarote 1", "Vista para o palco", null, 12, 50_000, ["friday", "saturday"]));
    }

    [Fact]
    public async Task Json_does_not_expose_is_active()
    {
        var owner = await Api.RegisterOwnerAsync();
        await Api.CreateSpaceAsync(owner.Token);

        var body = await (await Api.GetPublicSpacesResponseAsync(SlugOf(owner))).Content.ReadAsStringAsync();

        using var doc = JsonDocument.Parse(body);
        var names = PropertyNames(doc.RootElement).ToHashSet(StringComparer.OrdinalIgnoreCase);
        names.Should().Contain(["today", "maxDate", "spaces", "establishment"], body);
        names.Should().NotContain(["isActive", "deletedAt", "establishmentId"], body);
    }

    [Fact]
    public async Task Today_and_max_date_follow_the_sao_paulo_calendar()
    {
        // Next 02:59Z (still the previous day in Sao Paulo), then 03:00Z (midnight in Sao Paulo).
        var next = Factory.Clock.GetUtcNow().UtcDateTime.Date.AddDays(1);
        Factory.Clock.SetUtcNow(new DateTimeOffset(next.AddHours(2).AddMinutes(59), TimeSpan.Zero));
        var owner = await Api.RegisterOwnerAsync();
        var spaceDay = DateOnly.FromDateTime(next);

        var before = await Api.GetPublicSpacesAsync(SlugOf(owner));
        Factory.Clock.Advance(TimeSpan.FromMinutes(1));
        var after = await Api.GetPublicSpacesAsync(SlugOf(owner));

        before.Today.Should().Be(spaceDay.AddDays(-1));
        before.MaxDate.Should().Be(spaceDay.AddDays(-1).AddDays(60));
        after.Today.Should().Be(spaceDay);
        after.MaxDate.Should().Be(spaceDay.AddDays(60));
    }

    [Fact]
    public async Task List_is_empty_without_active_spaces()
    {
        var owner = await Api.RegisterOwnerAsync();
        await Api.CreateSpaceAsync(owner.Token, ApiDriver.DefaultSpace() with { IsActive = false });

        (await Api.GetPublicSpacesAsync(SlugOf(owner))).Spaces.Should().BeEmpty();
    }

    [Fact]
    public async Task Unknown_slug_returns_404_establishment_not_found()
    {
        await AssertProblemAsync(await Api.GetPublicSpacesResponseAsync("nao-existe"), 404, "establishment_not_found");
    }

    [Fact]
    public async Task Isolation_spaces_of_b_do_not_appear_under_the_slug_of_a()
    {
        var ownerA = await Api.RegisterOwnerAsync();
        var ownerB = await Api.RegisterOwnerAsync();
        var spaceA = await Api.CreateSpaceAsync(ownerA.Token, ApiDriver.DefaultSpace("Camarote A"));
        await Api.CreateSpaceAsync(ownerB.Token, ApiDriver.DefaultSpace("Camarote B"));

        (await Api.GetPublicSpacesAsync(SlugOf(ownerA))).Spaces.Should().ContainSingle().Which.Id.Should().Be(spaceA.Id);
    }

    [Fact]
    public async Task Token_of_another_establishment_does_not_change_the_result()
    {
        var ownerA = await Api.RegisterOwnerAsync();
        var ownerB = await Api.RegisterOwnerAsync();
        var spaceA = await Api.CreateSpaceAsync(ownerA.Token);

        var response = await Api.GetPublicSpacesResponseAsync(SlugOf(ownerA), Api.CreateClient(ownerB.Token));

        (await ApiDriver.ReadSuccessAsync<PublicSpaceListDto>(response, "spaces")).Spaces.Should().ContainSingle().Which.Id.Should().Be(spaceA.Id);
    }

    // ------------------------------------------------------------------ availability

    private IReadOnlyList<DateOnly> ExpectedDates(IEnumerable<DayOfWeek> days, params DateOnly[] reserved)
    {
        var today = Api.TodayInSaoPaulo();
        var enabled = days.ToHashSet();
        return Enumerable.Range(0, 61).Select(today.AddDays)
            .Where(d => enabled.Contains(d.DayOfWeek) && !reserved.Contains(d))
            .ToList();
    }

    [Fact]
    public async Task Availability_covers_today_to_max_date_with_only_enabled_weekdays()
    {
        var owner = await Api.RegisterOwnerAsync();
        var space = await Api.CreateSpaceAsync(owner.Token);

        var availability = await Api.GetAvailabilityAsync(SlugOf(owner), space.Id);

        availability.SpaceId.Should().Be(space.Id);
        availability.From.Should().Be(Api.TodayInSaoPaulo());
        availability.To.Should().Be(Api.TodayInSaoPaulo().AddDays(60));
        availability.AvailableDates.Should().Equal(ExpectedDates([DayOfWeek.Friday, DayOfWeek.Saturday]));
    }

    [Fact]
    public async Task Every_day_space_lists_the_whole_window()
    {
        var owner = await Api.RegisterOwnerAsync();
        var space = await Api.CreateSpaceAsync(owner.Token, ApiDriver.DefaultSpace() with { Weekdays = AllDays });

        (await Api.GetAvailabilityAsync(SlugOf(owner), space.Id)).AvailableDates.Should().HaveCount(61);
    }

    [Fact]
    public async Task Confirmed_reservation_removes_the_date_and_cancelled_one_does_not()
    {
        var owner = await Api.RegisterOwnerAsync();
        var space = await Api.CreateSpaceAsync(owner.Token);
        var friday = Api.Next(DayOfWeek.Friday);
        var saturday = Api.Next(DayOfWeek.Saturday);
        await Api.InsertReservationAsync(owner.EstablishmentId, space.Id, friday);
        await Api.InsertReservationAsync(owner.EstablishmentId, space.Id, saturday, status: "cancelled");

        var availability = await Api.GetAvailabilityAsync(SlugOf(owner), space.Id);

        availability.AvailableDates.Should().NotContain(friday).And.Contain(saturday);
        availability.AvailableDates.Should().Equal(ExpectedDates([DayOfWeek.Friday, DayOfWeek.Saturday], friday));
    }

    [Fact]
    public async Task Inactive_space_availability_returns_404_not_found()
    {
        var owner = await Api.RegisterOwnerAsync();
        var space = await Api.CreateSpaceAsync(owner.Token, ApiDriver.DefaultSpace() with { IsActive = false });

        await AssertProblemAsync(await Api.GetAvailabilityResponseAsync(SlugOf(owner), space.Id), 404, "not_found");
    }

    [Fact]
    public async Task Deleted_space_availability_returns_404_not_found()
    {
        var owner = await Api.RegisterOwnerAsync();
        var space = await Api.CreateSpaceAsync(owner.Token);
        (await Api.CreateClient(owner.Token).DeleteAsync($"/api/spaces/{space.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        await AssertProblemAsync(await Api.GetAvailabilityResponseAsync(SlugOf(owner), space.Id), 404, "not_found");
    }

    [Fact]
    public async Task Isolation_space_of_another_establishment_returns_404_not_found()
    {
        var ownerA = await Api.RegisterOwnerAsync();
        var ownerB = await Api.RegisterOwnerAsync();
        var spaceB = await Api.CreateSpaceAsync(ownerB.Token);

        await AssertProblemAsync(await Api.GetAvailabilityResponseAsync(SlugOf(ownerA), spaceB.Id), 404, "not_found");
    }

    [Fact]
    public async Task Unknown_space_returns_404_not_found()
    {
        var owner = await Api.RegisterOwnerAsync();

        await AssertProblemAsync(await Api.GetAvailabilityResponseAsync(SlugOf(owner), Guid.NewGuid()), 404, "not_found");
    }

    private static IEnumerable<string> PropertyNames(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Object => element.EnumerateObject().SelectMany(p => PropertyNames(p.Value).Prepend(p.Name)),
        JsonValueKind.Array => element.EnumerateArray().SelectMany(PropertyNames),
        _ => [],
    };
}
