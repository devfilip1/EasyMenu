using EasyMenu.IntegrationTests.Infrastructure;
using FluentAssertions;

namespace EasyMenu.IntegrationTests.Contract;

/// <summary>
/// Constitution II: the exposed API must match contracts/openapi.yaml at schema level
/// (operations, status codes, request/response schemas). See <see cref="OpenApiContractComparer"/> for the rules.
/// </summary>
public sealed class OpenApiContractTests(EasyMenuApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task Exposed_api_conforms_to_the_contract()
    {
        var contract = OpenApiDocuments.LoadContract();
        var generated = OpenApiDocuments.ParseJson(await Client.GetStringAsync("/openapi/v1.json"));

        var divergences = OpenApiContractComparer.Compare(contract, generated);

        divergences.Should().BeEmpty(
            "the API (/openapi/v1.json) must conform to contracts/openapi.yaml. {0} divergence(s):{1}{2}{1}",
            divergences.Count, Environment.NewLine, string.Join(Environment.NewLine, divergences.Select(d => "  - " + d)));
    }

    /// <summary>
    /// Features whose operations may still be <c>x-pending: true</c> (each tagged with <c>x-feature</c>). Everything else —
    /// the closed MVP 001 included — must be fully implemented. Empty it when the feature is done (full check again).
    /// </summary>
    /// <remarks>002 closed (T049): empty again, so any x-pending fails. Add the next feature here when its contract lands.</remarks>
    public static readonly string[] FeaturesInProgress = [];

    /// <summary>
    /// T090 + feature workflow: no <c>x-pending</c> outside the features in progress; pending operations must name their
    /// feature with <c>x-feature</c>; every feature in progress must have a <c>specs/{feature}/</c> folder.
    /// </summary>
    [Fact]
    public void Contract_has_no_pending_operations_outside_features_in_progress()
    {
        var specs = Path.Combine(OpenApiDocuments.RepositoryRoot(), "specs");

        var violations = OpenApiContractComparer.PendingViolations(
            OpenApiDocuments.LoadContract(), FeaturesInProgress, feature => Directory.Exists(Path.Combine(specs, feature)));

        violations.Should().BeEmpty(
            "only operations of a feature in progress (x-feature in [{0}]) may stay x-pending. Violations:{1}{2}{1}",
            string.Join(", ", FeaturesInProgress), Environment.NewLine, string.Join(Environment.NewLine, violations.Select(v => "  - " + v)));
    }
}
