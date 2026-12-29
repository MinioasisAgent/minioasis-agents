using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Api.Tests.Titles.TestDoubles;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using System.Net;
using System.Text;
using Xunit;

namespace Minioasis.Api.Tests.Titles.Endpoints;

/// <summary>
/// <c>findTitleByBarcode</c> of brief 059, part 3, through the real endpoint, mapper, and use case, with only the
/// gateway replaced (TS-005).
/// </summary>
public sealed class FindTitleByBarcodeEndpointTests
{
    [Theory]
    [InlineData("The Little Prince", """{"id":"12","title":"The Little Prince"}""")]
    [InlineData(null, """{"id":"12","title":null}""")]
    public async Task Returns_200_with_the_title_and_the_barcode_without_white_space_reaches_the_gateway(string? name, string expected)
    {
        Assert.True(TitleId.TryCreate(12, out var titleId));
        var koha = new FakeFindTitleByBarcodeGateway { Title = new TitleOfCopy(titleId, name) };
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, """{"barcode":"  mo/30001 "}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(expected, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(["mo/30001"], koha.Barcodes);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"barcode":null}""")]
    [InlineData("""{"barcode":30001}""")]
    [InlineData("""{"barcode":"30001","title":"The Little Prince"}""")]
    [InlineData("""["30001"]""")]
    [InlineData("")]
    public async Task Returns_400_invalid_request_for_a_body_in_another_form_without_calling_koha(string body)
    {
        var koha = new FakeFindTitleByBarcodeGateway();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, body);

        await ProblemAssert.IsInvalidRequestAsync(response);
        Assert.Empty(koha.Barcodes);
    }

    [Theory]
    [InlineData("  ")]
    [InlineData("123456789012345678901234567890123")]
    public async Task Rule_1_returns_400_invalid_barcode_without_calling_koha(string barcode)
    {
        var koha = new FakeFindTitleByBarcodeGateway();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, $$"""{"barcode":"{{barcode}}"}""");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "titles.invalid_barcode",
            "Invalid barcode",
            "The barcode must have from 1 to 32 characters.");
        Assert.Empty(koha.Barcodes);
    }

    [Fact]
    public async Task Rule_2_returns_404_barcode_not_found_when_no_copy_has_the_barcode()
    {
        await using var factory = HostWith(new FakeFindTitleByBarcodeGateway());

        using var response = await PostAsync(factory, """{"barcode":" 3000 "}""");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.NotFound,
            "titles.barcode_not_found",
            "Copy not found",
            "No copy has the barcode 3000.");
    }

    public static TheoryData<string, HttpStatusCode> KohaFailures => new()
    {
        { KohaErrorDefinitions.AuthenticationFailed.Code, HttpStatusCode.InternalServerError },
        { KohaErrorDefinitions.InvalidResponse.Code, HttpStatusCode.BadGateway },
        { KohaErrorDefinitions.Unavailable.Code, HttpStatusCode.ServiceUnavailable },
    };

    [Theory]
    [MemberData(nameof(KohaFailures))]
    public async Task Masks_each_failure_of_koha(string code, HttpStatusCode status)
    {
        ApplicationErrorDefinition[] failures =
            [KohaErrorDefinitions.AuthenticationFailed, KohaErrorDefinitions.InvalidResponse, KohaErrorDefinitions.Unavailable];
        var failure = failures.Single(definition => definition.Code == code);
        await using var factory = HostWith(new FakeFindTitleByBarcodeGateway { Failure = new KohaFailedException(failure, "Koha failed.") });

        using var response = await PostAsync(factory, """{"barcode":"30001"}""");

        await ProblemAssert.IsMaskedAsync(response, status);
    }

    private static ApiTestHostFactory HostWith(FakeFindTitleByBarcodeGateway koha) =>
        new(services =>
        {
            services.RemoveAll<IFindTitleByBarcodeGateway>();
            services.AddSingleton<IFindTitleByBarcodeGateway>(koha);
        });

    private static Task<HttpResponseMessage> PostAsync(ApiTestHostFactory factory, string body) =>
        factory.CreateStaffClient().PostAsync(
            "/api/v1/titles/find-by-barcode",
            new StringContent(body, Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);
}
