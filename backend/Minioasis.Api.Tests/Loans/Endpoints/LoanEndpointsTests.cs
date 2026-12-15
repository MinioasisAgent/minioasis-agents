using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Minioasis.Api.Tests.Loans.TestDoubles;
using Minioasis.Api.Tests.Patrons.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.Results;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Api.Tests.Loans.Endpoints;

/// <summary>
/// <c>checkOutBook</c> and <c>listPatronLoans</c> through the real endpoints, mapper, and use cases, with only the gateways
/// replaced (TS-005).
/// </summary>
public sealed class LoanEndpointsTests
{
    [Fact]
    public async Task Checks_out_the_book_and_answers_201_with_the_loan_and_the_trimmed_barcode_reaches_koha()
    {
        var koha = new FakeLoanGateways();
        await using var factory = HostWith(koha);

        using var response = await CheckOutAsync(factory, "42", """{"barcode":"  MO-0001 ","other":1}""");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                { "itemId": "232", "bibliographicRecordId": "233", "barcode": "MO-0001", "title": "The Little Prince",
                  "checkoutDate": "2026-12-09T00:21:46+08:00", "dueDate": "2099-12-23", "overdue": false, "renewals": 0, "lost": false }
                """),
            body), body?.ToJsonString());
        Assert.Equal(42, koha.LastPatronId!.Value);
        Assert.Equal("MO-0001", koha.LastBarcode!.Value);
    }

    [Fact]
    public async Task Lists_the_loans_in_order_with_null_for_a_missing_barcode_or_title_and_overdue_from_the_backend()
    {
        var koha = new FakeLoanGateways
        {
            Loans = ListPatronLoansGatewayResult.Listed(
            [
                FakeLoanGateways.Loan(232, "2020-01-01T09:00:00+08:00", "2020-01-15T23:59:00+08:00", barcode: null, title: null),
                FakeLoanGateways.Loan(300, "2099-01-02T10:00:00+08:00", "2099-01-16T23:59:00+08:00", renewals: 2),
            ]),
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/77/loans", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                {
                  "loans": [
                    { "itemId": "300", "bibliographicRecordId": "301", "barcode": "MO-0001", "title": "The Little Prince",
                      "checkoutDate": "2099-01-02T10:00:00+08:00", "dueDate": "2099-01-16", "overdue": false, "renewals": 2, "lost": false },
                    { "itemId": "232", "bibliographicRecordId": "233", "barcode": null, "title": null,
                      "checkoutDate": "2020-01-01T09:00:00+08:00", "dueDate": "2020-01-15", "overdue": true, "renewals": 0, "lost": false }
                  ],
                  "renewalsAllowed": 2
                }
                """),
            body), body?.ToJsonString());
        Assert.Equal(77, koha.LastPatronId!.Value);
        Assert.Equal("M3", koha.LastPatronTypeCode);
    }

    [Fact]
    public async Task Rule_021_10_lists_null_renewals_when_koha_holds_no_usable_number()
    {
        await using var factory = HostWith(new FakeLoanGateways { RenewalsAllowed = GetRenewalsAllowedGatewayResult.Read(null) });

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/loans", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("""{"loans":[],"renewalsAllowed":null}""", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(GetRenewalsAllowedOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(GetRenewalsAllowedOutcome.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData(GetRenewalsAllowedOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Rule_021_11_masks_each_koha_failure_of_the_renewal_rule_read(GetRenewalsAllowedOutcome outcome, HttpStatusCode status)
    {
        await using var factory = HostWith(new FakeLoanGateways { RenewalsAllowed = GetRenewalsAllowedGatewayResult.Failed(outcome) });

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/loans", TestContext.Current.CancellationToken);

        await ProblemAssert.IsMaskedAsync(response, status);
    }

    [Fact]
    public async Task Lists_no_loans_as_an_empty_list()
    {
        await using var factory = HostWith(new FakeLoanGateways());

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/loans", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("""{"loans":[],"renewalsAllowed":2}""", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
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
    public async Task Returns_400_invalid_request_without_calling_koha(string name, string? body, string? contentType)
    {
        var koha = new FakeLoanGateways();
        await using var factory = HostWith(koha);
        using var content = body is null ? null : new ByteArrayContent(Encoding.UTF8.GetBytes(body));
        if (content is not null && contentType is not null)
        {
            content.Headers.TryAddWithoutValidation("Content-Type", contentType);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/patrons/42/loans") { Content = content };
        using var response = await factory.CreateStaffClient().SendAsync(request, TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, "loans.invalid_request", "Invalid request", "The request must be a JSON object.");
        Assert.True(koha.Calls == 0, name);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \\t\\u3000 ")]
    [InlineData("123456789012345678901234567890123")]
    public async Task Rule_007_1_returns_400_invalid_barcode_without_calling_koha(string barcode)
    {
        var koha = new FakeLoanGateways();
        await using var factory = HostWith(koha);

        using var response = await CheckOutAsync(factory, "42", $$"""{"barcode":"{{barcode}}"}""");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.BadRequest, "loans.invalid_barcode", "Invalid barcode", "Scan or type a barcode of 1 to 32 characters.");
        Assert.Equal(0, koha.Calls);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    public async Task Returns_400_invalid_identifier_for_an_invalid_patron_id_without_calling_koha(string method)
    {
        var koha = new FakeLoanGateways();
        await using var factory = HostWith(koha);
        using var request = new HttpRequestMessage(new HttpMethod(method), "/api/v1/patrons/007/loans")
        {
            Content = method == "POST" ? new StringContent("""{"barcode":"MO-0001"}""", Encoding.UTF8, "application/json") : null,
        };

        using var response = await factory.CreateStaffClient().SendAsync(request, TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "patrons.invalid_identifier",
            "Invalid patron identifier",
            "The patron identifier must be a valid positive identifier.");
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Rule_007_2_returns_404_patron_not_found_for_either_route()
    {
        await using var checkOut = HostWith(new FakeLoanGateways { Patron = GetPatronGatewayResult.Failed(GetPatronOutcome.NotFound) });
        await using var list = HostWith(new FakeLoanGateways { Loans = ListPatronLoansGatewayResult.Failed(ListPatronLoansOutcome.PatronNotFound) });

        using var checkedOut = await CheckOutAsync(checkOut, "42", """{"barcode":"MO-0001"}""");
        using var listed = await list.CreateStaffClient().GetAsync("/api/v1/patrons/42/loans", TestContext.Current.CancellationToken);

        foreach (var response in new[] { checkedOut, listed })
        {
            await ProblemAssert.HasShapeAsync(
                response, HttpStatusCode.NotFound, "patrons.not_found", "Patron not found", "No patron was found with identifier 42.");
        }
    }

    [Fact]
    public async Task Returns_404_book_not_found_with_the_trimmed_barcode()
    {
        await using var factory = HostWith(new FakeLoanGateways { CheckOut = CheckOutBookGatewayResult.Failed(CheckOutBookOutcome.ItemNotFound) });

        using var response = await CheckOutAsync(factory, "42", """{"barcode":" MO-9999 "}""");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.NotFound, "loans.item_not_found", "Book not found", "No book has the barcode MO-9999.");
    }

    public static TheoryData<CheckOutBookOutcome, string, string, string> Refusals => new()
    {
        { CheckOutBookOutcome.AlreadyOnLoan, "loans.already_on_loan", "Already on loan", "This book is already on loan to this patron." },
        { CheckOutBookOutcome.PatronExpired, "loans.patron_expired", "Membership expired", "This patron's membership has expired, so the patron cannot borrow." },
        { CheckOutBookOutcome.PatronBlocked, "loans.patron_blocked", "Patron cannot borrow", "This patron cannot borrow now, for example because of overdue books or a restriction." },
        { CheckOutBookOutcome.PatronOwes, "loans.patron_owes", "Patron owes money", "This patron owes more than the library allows for borrowing." },
        { CheckOutBookOutcome.TooMany, "loans.too_many", "Book limit reached", "This patron already has as many books as the patron type allows." },
        { CheckOutBookOutcome.OnLoanToAnother, "loans.on_loan_to_another", "On loan to another patron", "This book is on loan to another patron. Record its return first." },
        { CheckOutBookOutcome.Reserved, "loans.reserved", "Reserved", "This book is reserved for another patron." },
        { CheckOutBookOutcome.NotForLoan, "loans.not_for_loan", "Not for loan", "This book cannot be checked out, because it is marked as not for loan, withdrawn, or lost." },
    };

    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task Rule_007_4_returns_409_with_the_title_and_detail_of_each_refusal(CheckOutBookOutcome outcome, string code, string title, string detail)
    {
        await using var factory = HostWith(new FakeLoanGateways { CheckOut = CheckOutBookGatewayResult.Failed(outcome) });

        using var response = await CheckOutAsync(factory, "42", """{"barcode":"MO-0001"}""");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.Conflict, code, title, detail);
    }

    [Fact]
    public async Task Rule_030_3_a_patron_who_owes_the_deposit_gets_409_owes_deposit_with_both_amounts_and_nothing_is_checked_out()
    {
        var koha = new FakeLoanGateways();
        var standing = new FakeStandingGateways
        {
            Balance = 50m,
            Categories = [new PatronCategory("M3", "Patron 3", 0m, IsStaff: false, MembershipMonths: 12, Deposit: 50)],
        };
        await using var factory = HostWith(koha, standing);

        using var response = await CheckOutAsync(factory, "42", """{"barcode":"MO-0001"}""");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.Conflict, "patrons.owes_deposit", "Owes the deposit",
            "The patron owes 50.00, which is at least the deposit of 50.00. Take payment first.");
        Assert.Null(koha.LastBarcode);
    }

    [Fact]
    public async Task Rule_036_3_a_patron_whose_late_books_reach_the_deposit_gets_409_with_the_three_amounts_and_nothing_is_checked_out()
    {
        var koha = new FakeLoanGateways { Loans = ListPatronLoansGatewayResult.Listed([FakeStandingGateways.LateLoan(10)]) };
        var standing = new FakeStandingGateways
        {
            Balance = 40.5m,
            FinePerDay = 1m,
            Categories = [new PatronCategory("M3", "Patron 3", 0m, IsStaff: false, MembershipMonths: 12, Deposit: 50)],
        };
        await using var factory = HostWith(koha, standing);

        using var response = await CheckOutAsync(factory, "42", """{"barcode":"MO-0001"}""");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.Conflict, "patrons.late_books_reach_deposit", "Late books reach the deposit",
            "The patron owes 40.50 and 10.00 so far for late books not yet returned, which together reach the deposit of 50.00. "
            + "Take the late books back and take payment first.");
        Assert.Null(koha.LastBarcode);
    }

    [Fact]
    public async Task Rule_030_3_a_terminated_patron_gets_409_terminated()
    {
        var koha = new FakeLoanGateways
        {
            Patron = GetPatronGatewayResult.Found(new GetPatronResponse(
                "42", "1043", "Mei Ling", "Tan", null, "2026-12-04", "2027-12-04", "M3", PatronGender.Female,
                null, null, null, null, null, null, null, null, null, null, Expired: false,
                Termination: new PatronTermination(new DateOnly(2026, 11, 1), TerminationReason.RulesBroken))),
        };
        await using var factory = HostWith(koha);

        using var response = await CheckOutAsync(factory, "42", """{"barcode":"MO-0001"}""");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.Conflict, "patrons.terminated", "Patron terminated", "This patron has been terminated.");
        Assert.Null(koha.LastBarcode);
    }

    [Fact]
    public async Task Rule_007_4_a_refusal_for_another_reason_names_kohas_codes()
    {
        await using var factory = HostWith(new FakeLoanGateways { CheckOut = CheckOutBookGatewayResult.Refused(["AGE_RESTRICTION", "BIBLIO_ALREADY_ISSUED"]) });

        using var response = await CheckOutAsync(factory, "42", """{"barcode":"MO-0001"}""");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.Conflict,
            "loans.refused",
            "Loan refused",
            "This loan is not allowed (AGE_RESTRICTION, BIBLIO_ALREADY_ISSUED). Tell the maintainer.");
    }

    [Fact]
    public async Task Rule_007_6_a_refusal_without_codes_says_no_reason_given()
    {
        await using var factory = HostWith(new FakeLoanGateways { CheckOut = CheckOutBookGatewayResult.Refused([]) });

        using var response = await CheckOutAsync(factory, "42", """{"barcode":"MO-0001"}""");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.Conflict,
            "loans.refused",
            "Loan refused",
            "This loan is not allowed (no reason given). Tell the maintainer.");
    }

    [Theory]
    [InlineData(CheckOutBookOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(CheckOutBookOutcome.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData(CheckOutBookOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Rule_007_10_masks_each_koha_failure_of_the_loan_and_logs_the_operation(CheckOutBookOutcome outcome, HttpStatusCode status)
    {
        await using var factory = HostWith(new FakeLoanGateways { CheckOut = CheckOutBookGatewayResult.Failed(outcome) });

        using var response = await CheckOutAsync(factory, "42", """{"barcode":"MO-0001"}""");

        await ProblemAssert.IsMaskedAsync(response, status);
        Assert.Contains(factory.Logs.Entries, entry => entry.Level == LogLevel.Error && entry.Message.Contains("loans.check_out", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(ListPatronLoansOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(ListPatronLoansOutcome.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData(ListPatronLoansOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Rule_007_10_masks_each_koha_failure_of_the_list_and_logs_the_operation(ListPatronLoansOutcome outcome, HttpStatusCode status)
    {
        await using var factory = HostWith(new FakeLoanGateways { Loans = ListPatronLoansGatewayResult.Failed(outcome) });

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/loans", TestContext.Current.CancellationToken);

        await ProblemAssert.IsMaskedAsync(response, status);
        Assert.Contains(factory.Logs.Entries, entry => entry.Level == LogLevel.Error && entry.Message.Contains("loans.list", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Refuses_a_request_without_staff_sign_in_without_calling_koha()
    {
        var koha = new FakeLoanGateways();
        await using var factory = HostWith(koha);
        using var content = new StringContent("""{"barcode":"MO-0001"}""", Encoding.UTF8, "application/json");

        using var checkedOut = await factory.CreateClient().PostAsync("/api/v1/patrons/42/loans", content, TestContext.Current.CancellationToken);
        using var listed = await factory.CreateClient().GetAsync("/api/v1/patrons/42/loans", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, checkedOut.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, listed.StatusCode);
        Assert.Equal(0, koha.Calls);
    }

    private static ApiTestHostFactory HostWith(FakeLoanGateways koha, FakeStandingGateways? standing = null) =>
        new(services =>
        {
            services.RemoveAll<IGetPatronGateway>();
            services.RemoveAll<ICheckOutBookGateway>();
            services.RemoveAll<IListPatronLoansGateway>();
            services.RemoveAll<IGetRenewalsAllowedGateway>();
            services.AddSingleton<IGetPatronGateway>(koha);
            services.AddSingleton<ICheckOutBookGateway>(koha);
            services.AddSingleton<IListPatronLoansGateway>(koha);
            services.AddSingleton<IGetRenewalsAllowedGateway>(koha);
            services.AddStanding(standing ?? new(), loans: false);
        });

    private static Task<HttpResponseMessage> CheckOutAsync(ApiTestHostFactory factory, string id, string body)
    {
        var content = new StringContent(body, Encoding.UTF8, "application/json");
        return factory.CreateStaffClient().PostAsync($"/api/v1/patrons/{id}/loans", content, TestContext.Current.CancellationToken);
    }
}
