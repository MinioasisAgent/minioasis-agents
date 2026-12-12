using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Patrons.UseCases;

public sealed class GetPatronUseCaseTests
{
    private static readonly GetPatronResponse Record = new(
        "42", "1043", "Mei Ling", "Tan", null, "2026-12-04", "2027-12-04", "M3", "FAMILY", PatronGender.Female,
        "900101011234", "012", null, null, null, null, null, null, null, null, Expired: false);

    [Fact]
    public async Task Behavior_21_returns_the_record_that_the_gateway_found()
    {
        var gateway = new FakeGetPatronGateway(GetPatronGatewayResult.Found(Record));

        var result = await new GetPatronUseCase(gateway).ExecuteAsync(new GetPatronRequest("42"), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Same(Record, result.Value);
        Assert.Equal(42, gateway.LastPatronId!.Value);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("01")]
    [InlineData("1.0")]
    [InlineData("abc")]
    [InlineData("2147483648")]
    [InlineData(null)]
    [InlineData("")]
    public async Task Behavior_24_refuses_an_invalid_id_without_calling_koha(string? id)
    {
        var gateway = new FakeGetPatronGateway(GetPatronGatewayResult.Found(Record));

        var result = await new GetPatronUseCase(gateway).ExecuteAsync(new GetPatronRequest(id), TestContext.Current.CancellationToken);

        Assert.Same(PatronErrorDefinitions.InvalidIdentifier, result.Error!.Definition);
        Assert.Equal("patrons.get", result.Error.Operation);
        Assert.Equal(0, gateway.Calls);
    }

    [Fact]
    public async Task Behavior_23_reports_a_patron_that_koha_does_not_have_as_not_found_with_its_number()
    {
        var gateway = new FakeGetPatronGateway(GetPatronGatewayResult.Failed(GetPatronOutcome.NotFound));

        var result = await new GetPatronUseCase(gateway).ExecuteAsync(new GetPatronRequest("2147483647"), TestContext.Current.CancellationToken);

        Assert.Same(PatronErrorDefinitions.NotFound, result.Error!.Definition);
        Assert.Equal("2147483647", result.Error.Metadata["id"]);
    }

    [Theory]
    [InlineData(GetPatronOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(GetPatronOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(GetPatronOutcome.Unavailable, "koha.unavailable")]
    public async Task Behavior_24_each_failure_of_the_gateway_gives_its_error(GetPatronOutcome outcome, string code)
    {
        var gateway = new FakeGetPatronGateway(GetPatronGatewayResult.Failed(outcome));

        var result = await new GetPatronUseCase(gateway).ExecuteAsync(new GetPatronRequest("42"), TestContext.Current.CancellationToken);

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("patrons.get", result.Error.Operation);
    }
}
