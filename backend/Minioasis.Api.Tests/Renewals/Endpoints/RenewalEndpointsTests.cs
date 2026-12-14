using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Minioasis.Api.Tests.Loans.TestDoubles;
using Minioasis.Api.Tests.Patrons.TestDoubles;
using Minioasis.Api.Tests.Renewals.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Renewals.Abstractions;
using Minioasis.Application.Renewals.Outcomes;
using Minioasis.Application.Renewals.Results;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Api.Tests.Renewals.Endpoints;

/// <summary>
/// <c>renewLoan</c> and <c>renewLoanByBarcode</c> through the real endpoints, mapper, and use case, with only the
/// gateways replaced (TS-005).
/// </summary>
public sealed class RenewalEndpointsTests
{
    private const string RenewedLoan = """
        { "itemId": "232", "bibliographicRecordId": "233", "barcode": "MO-0001", "title": "The Little Prince",
          "checkoutDate": "2026-12-09T00:21:46+08:00", "dueDate": "2100-01-06", "overdue": false, "renewals": 2, "lost": false }
        """;

    [Fact]
    public async Task Renews_the_loan_of_the_item_in_the_route_and_answers_200_with_the_renewed_loan()
    {
        var koha = new FakeRenewalGateways();
        await using var factory = HostWith(koha);

        using var response = await RenewAsync(factory, "42", "232");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(RenewedLoan), body), body?.ToJsonString());
        Assert.Equal(42, koha.LastPatronId!.Value);
        Assert.Equal(5232, koha.LastLoanId!.Value);
        Assert.Equal(1, koha.Renewals);
    }

    [Fact]
    public async Task Renews_by_the_trimmed_barcode_and_answers_200_with_the_renewed_loan()
    {
        var koha = new FakeRenewalGateways();
        await using var factory = HostWith(koha);

        using var response = await RenewByBarcodeAsync(factory, "42", """{"barcode":"  MO-0001 ","other":1}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(RenewedLoan), body), body?.ToJsonString());
        Assert.Equal("MO-0001", koha.LastBarcode!.Value);
        Assert.Equal(5232, koha.LastLoanId!.Value);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("01")]
    [InlineData("abc")]
    [InlineData("2147483648")]
    public async Task Rule_021_1_returns_400_invalid_item_identifier_without_calling_koha(string itemId)
    {
        var koha = new FakeRenewalGateways();
        await using var factory = HostWith(koha);

        using var response = await RenewAsync(factory, "42", itemId);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "renewals.invalid_identifier",
            "Invalid item identifier",
            "The item identifier must be a valid positive identifier.");
        Assert.Equal(0, koha.Calls);
    }

    public static TheoryData<string, string?, string?> MalformedBodies => new()
    {
        { "no body", null, null },
        { "array", """["MO-0001"]""", "application/json" },
        { "not JSON", "barcode=MO-0001", "application/json" },
        { "text/plain", """{"barcode":"MO-0001"}""", "text/plain" },
        { "barcode missing", """{"code":"MO-0001"}""", "application/json" },
        { "barcode null", """{"barcode":null}""", "application/json" },
        { "barcode number", """{"barcode":1234}""", "application/json" },
    };

    [Theory]
    [MemberData(nameof(MalformedBodies))]
    public async Task Rule_021_1_returns_400_invalid_request_without_calling_koha(string name, string? body, string? contentType)
    {
        var koha = new FakeRenewalGateways();
        await using var factory = HostWith(koha);
        using var content = body is null ? null : new StringContent(body, Encoding.UTF8, contentType!);

        using var response = await factory.CreateStaffClient().PostAsync("/api/v1/patrons/42/renewals", content, TestContext.Current.CancellationToken);

        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, name);
        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.BadRequest, "renewals.invalid_request", "Invalid request", "The request must be a JSON object.");
        Assert.Equal(0, koha.Calls);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("123456789012345678901234567890123")]
    public async Task Rule_021_1_returns_400_invalid_barcode_without_calling_koha(string barcode)
    {
        var koha = new FakeRenewalGateways();
        await using var factory = HostWith(koha);

        using var response = await RenewByBarcodeAsync(factory, "42", new JsonObject { ["barcode"] = barcode }.ToJsonString());

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.BadRequest, "renewals.invalid_barcode", "Invalid barcode", "Scan or type a barcode of 1 to 32 characters.");
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Returns_400_invalid_patron_identifier_on_both_routes_without_calling_koha()
    {
        var koha = new FakeRenewalGateways();
        await using var factory = HostWith(koha);

        using var renewed = await RenewAsync(factory, "0", "232");
        using var renewedByBarcode = await RenewByBarcodeAsync(factory, "abc", """{"barcode":"MO-0001"}""");

        foreach (var response in new[] { renewed, renewedByBarcode })
        {
            await ProblemAssert.HasShapeAsync(
                response,
                HttpStatusCode.BadRequest,
                "patrons.invalid_identifier",
                "Invalid patron identifier",
                "The patron identifier must be a valid positive identifier.");
        }

        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Rule_021_2_returns_404_patron_not_found()
    {
        await using var factory = HostWith(new FakeRenewalGateways { Patron = GetPatronGatewayResult.Failed(GetPatronOutcome.NotFound) });

        using var response = await RenewAsync(factory, "42", "232");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.NotFound, "patrons.not_found", "Patron not found", "No patron was found with identifier 42.");
    }

    [Fact]
    public async Task Rule_021_3_returns_404_book_not_found_with_the_trimmed_barcode()
    {
        await using var factory = HostWith(new FakeRenewalGateways
        {
            Item = FindItemByBarcodeGatewayResult.Failed(FindItemByBarcodeOutcome.NotFound),
        });

        using var response = await RenewByBarcodeAsync(factory, "42", """{"barcode":" MO-9999 "}""");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.NotFound, "renewals.book_not_found", "Book not found", "No book has the barcode MO-9999.");
    }

    [Fact]
    public async Task Rule_021_5_returns_404_not_on_loan_for_an_item_that_is_not_on_loan_to_the_patron()
    {
        var koha = new FakeRenewalGateways();
        await using var factory = HostWith(koha);

        using var response = await RenewAsync(factory, "42", "233");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.NotFound, "renewals.not_on_loan", "Not on loan", "This book is not on loan to this patron.");
        Assert.Equal(0, koha.Renewals);
    }

    [Fact]
    public async Task Rule_021_2_returns_409_patron_expired_and_renews_nothing()
    {
        var koha = new FakeRenewalGateways
        {
            Patron = GetPatronGatewayResult.Found(new FakeRenewalGateways().Patron.Patron! with { Expired = true }),
        };
        await using var factory = HostWith(koha);

        using var response = await RenewAsync(factory, "42", "232");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.Conflict,
            "renewals.patron_expired",
            "Membership expired",
            "This patron's membership has expired, so the patron cannot renew.");
        Assert.Equal(0, koha.Renewals);
    }

    [Fact]
    public async Task Rule_021_4_returns_409_overdue_for_an_overdue_loan_and_renews_nothing()
    {
        var koha = new FakeRenewalGateways
        {
            Loans = ListPatronLoansGatewayResult.Listed([FakeLoanGateways.Loan(232, "2020-01-01T09:00:00+08:00", "2020-01-15T23:59:00+08:00")]),
        };
        await using var factory = HostWith(koha);

        using var response = await RenewAsync(factory, "42", "232");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.Conflict, "renewals.overdue", "Overdue", "This book is overdue, so it cannot be renewed. Return it first.");
        Assert.Equal(0, koha.Renewals);
    }

    public static TheoryData<RenewLoanOutcome, HttpStatusCode, string, string, string> Refusals => new()
    {
        { RenewLoanOutcome.NotOnLoan, HttpStatusCode.NotFound, "renewals.not_on_loan", "Not on loan", "This book is not on loan to this patron." },
        {
            RenewLoanOutcome.LimitReached, HttpStatusCode.Conflict, "renewals.limit_reached", "Renewal limit reached",
            "This book has been renewed as many times as the patron type allows."
        },
        {
            RenewLoanOutcome.Reserved, HttpStatusCode.Conflict, "renewals.reserved", "Reserved",
            "Another patron is waiting for this book, so it cannot be renewed."
        },
        {
            RenewLoanOutcome.Overdue, HttpStatusCode.Conflict, "renewals.overdue", "Overdue",
            "This book is overdue, so it cannot be renewed. Return it first."
        },
        {
            RenewLoanOutcome.PatronBlocked, HttpStatusCode.Conflict, "renewals.patron_blocked", "Patron cannot renew",
            "Koha does not allow this patron to renew now because of a restriction."
        },
        {
            RenewLoanOutcome.PatronOwes, HttpStatusCode.Conflict, "renewals.patron_owes", "Patron owes money",
            "This patron owes more than Koha allows for renewing."
        },
        {
            RenewLoanOutcome.TooSoon, HttpStatusCode.Conflict, "renewals.too_soon", "Too soon to renew",
            "Koha does not allow this book to be renewed yet."
        },
    };

    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task Rules_021_5_and_6_answer_each_refusal_of_koha_with_its_status_title_and_detail(
        RenewLoanOutcome outcome,
        HttpStatusCode status,
        string code,
        string title,
        string detail)
    {
        await using var factory = HostWith(new FakeRenewalGateways { Renewal = RenewLoanGatewayResult.Failed(outcome) });

        using var response = await RenewByBarcodeAsync(factory, "42", """{"barcode":"MO-0001"}""");

        await ProblemAssert.HasShapeAsync(response, status, code, title, detail);
    }

    [Fact]
    public async Task Rule_021_6_a_refusal_for_another_reason_names_kohas_code()
    {
        await using var factory = HostWith(new FakeRenewalGateways { Renewal = RenewLoanGatewayResult.Refused("item_denied_renewal") });

        using var response = await RenewAsync(factory, "42", "232");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.Conflict,
            "renewals.refused",
            "Renewal refused",
            "Koha does not allow this renewal (item_denied_renewal). Tell the maintainer.");
    }

    [Theory]
    [InlineData(RenewLoanOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(RenewLoanOutcome.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData(RenewLoanOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Rule_021_11_masks_each_koha_failure_of_the_renewal_and_logs_the_operation(RenewLoanOutcome outcome, HttpStatusCode status)
    {
        var koha = new FakeRenewalGateways { Renewal = RenewLoanGatewayResult.Failed(outcome) };
        await using var factory = HostWith(koha);

        using var renewed = await RenewAsync(factory, "42", "232");
        using var renewedByBarcode = await RenewByBarcodeAsync(factory, "42", """{"barcode":"MO-0001"}""");

        await ProblemAssert.IsMaskedAsync(renewed, status);
        await ProblemAssert.IsMaskedAsync(renewedByBarcode, status);
        var operations = factory.Logs.Entries.Where(entry => entry.Level == LogLevel.Error).Select(entry => entry.Values["Operation"]);
        Assert.Equal(["renewals.renew", "renewals.renew_by_barcode"], operations);
        Assert.Equal(2, koha.Renewals);
    }

    [Fact]
    public async Task Refuses_a_request_without_staff_sign_in_without_calling_koha()
    {
        var koha = new FakeRenewalGateways();
        await using var factory = HostWith(koha);
        using var content = new StringContent("""{"barcode":"MO-0001"}""", Encoding.UTF8, "application/json");

        using var renewed = await factory.CreateClient().PostAsync("/api/v1/patrons/42/loans/232/renewal", content: null, TestContext.Current.CancellationToken);
        using var renewedByBarcode = await factory.CreateClient().PostAsync("/api/v1/patrons/42/renewals", content, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, renewed.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, renewedByBarcode.StatusCode);
        Assert.Equal(0, koha.Calls);
    }

    private static ApiTestHostFactory HostWith(FakeRenewalGateways koha, FakeStandingGateways? standing = null) =>
        new(services =>
        {
            services.RemoveAll<IGetPatronGateway>();
            services.RemoveAll<IFindItemByBarcodeGateway>();
            services.RemoveAll<IListPatronLoansGateway>();
            services.RemoveAll<IRenewLoanGateway>();
            services.AddSingleton<IGetPatronGateway>(koha);
            services.AddSingleton<IFindItemByBarcodeGateway>(koha);
            services.AddSingleton<IListPatronLoansGateway>(koha);
            services.AddSingleton<IRenewLoanGateway>(koha);
            services.AddStanding(standing ?? new());
        });

    private static Task<HttpResponseMessage> RenewAsync(ApiTestHostFactory factory, string id, string itemId) =>
        factory.CreateStaffClient().PostAsync($"/api/v1/patrons/{id}/loans/{itemId}/renewal", content: null, TestContext.Current.CancellationToken);

    private static Task<HttpResponseMessage> RenewByBarcodeAsync(ApiTestHostFactory factory, string id, string body)
    {
        var content = new StringContent(body, Encoding.UTF8, "application/json");
        return factory.CreateStaffClient().PostAsync($"/api/v1/patrons/{id}/renewals", content, TestContext.Current.CancellationToken);
    }
}
