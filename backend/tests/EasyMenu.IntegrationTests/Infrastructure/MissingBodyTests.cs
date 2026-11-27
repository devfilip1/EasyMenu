using System.Net;
using System.Text;
using FluentAssertions;

namespace EasyMenu.IntegrationTests.Infrastructure;

/// <summary>
/// Regression of MissingBodyAwareContentTypeFilter outside the pickup endpoint (review 7, T163): a request with no
/// body at all to an endpoint that requires one is 400 <c>validation_failed</c> (not 415), a body of an unsupported
/// media type is 415, and the <c>errors</c> key of a missing body is the neutral <c>body</c> — it never leaks the
/// action parameter name (<c>""</c>, <c>request</c>, ...).
/// </summary>
public sealed class MissingBodyTests(EasyMenuApiFactory factory) : IntegrationTestBase(factory)
{
    private static readonly string[] LeakedKeys = ["", "request", "$", "model", "command"];

    private static void AssertMissingBodyErrors(ProblemResult problem)
    {
        problem.Status.Should().Be(400, problem.RawBody);
        problem.MediaType.Should().Be("application/problem+json");
        problem.Code.Should().Be("validation_failed");
        problem.Errors.Keys.Should().Equal(["body"], "a missing body is reported under the neutral key 'body': {0}", problem.RawBody);
        problem.Errors.Keys.Should().NotContain(LeakedKeys);
        problem.Errors["body"].Should().NotBeEmpty();
    }

    // ------------------------------------------------------------------ POST /api/categories

    [Fact]
    public async Task Post_category_without_body_returns_400_validation_failed_under_the_body_key()
    {
        var owner = await Api.RegisterOwnerAsync();

        var response = await Api.CreateClient(owner.Token).PostAsync("/api/categories", content: null);

        AssertMissingBodyErrors(await ApiDriver.ReadProblemAsync(response));
        (await Api.ListCategoriesAsync(owner.Token)).Should().BeEmpty();
    }

    [Fact]
    public async Task Post_category_with_text_plain_returns_415()
    {
        var owner = await Api.RegisterOwnerAsync();

        var response = await Api.CreateClient(owner.Token)
            .PostAsync("/api/categories", new StringContent("Drinks", Encoding.UTF8, "text/plain"));

        response.StatusCode.Should().Be(HttpStatusCode.UnsupportedMediaType, await response.Content.ReadAsStringAsync());
        (await Api.ListCategoriesAsync(owner.Token)).Should().BeEmpty();
    }

    [Fact]
    public async Task Post_category_with_empty_json_object_keeps_field_level_errors()
    {
        var owner = await Api.RegisterOwnerAsync();

        var problem = await ApiDriver.ReadProblemAsync(await Api.CreateClient(owner.Token)
            .PostAsync("/api/categories", new StringContent("{}", Encoding.UTF8, "application/json")));

        problem.Status.Should().Be(400, problem.RawBody);
        problem.Code.Should().Be("validation_failed");
        problem.Errors.Keys.Should().Contain("name").And.NotContain(LeakedKeys);
    }

    // ------------------------------------------------------------------ same rule on other endpoints

    [Fact]
    public async Task Put_establishment_without_body_uses_the_body_key()
    {
        var owner = await Api.RegisterOwnerAsync();

        AssertMissingBodyErrors(await ApiDriver.ReadProblemAsync(
            await Api.CreateClient(owner.Token).PutAsync("/api/establishment", content: null)));
    }

    [Fact]
    public async Task Pickup_without_body_uses_the_body_key()
    {
        var owner = await Api.RegisterOwnerAsync();
        var menu = await Api.CreateMenuAsync(owner.Token);
        var (_, order) = await Api.PlaceKitchenOrderAsync(owner, null, new PlaceOrderLine(menu.Batata.Id, 1));

        AssertMissingBodyErrors(await ApiDriver.ReadProblemAsync(await Api.PutPickupRawAsync(owner.Token, order.Id, content: null)));
    }

    [Fact]
    public async Task Login_without_body_uses_the_body_key()
    {
        AssertMissingBodyErrors(await ApiDriver.ReadProblemAsync(await Client.PostAsync("/api/auth/login", content: null)));
    }
}
