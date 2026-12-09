using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Minioasis.Api.Tests.Loans.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Results;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Api.Tests.Loans.Endpoints;

/// <summary>
/// <c>lendBook</c> and <c>listMemberLoans</c> through the real endpoints, mapper, and use cases, with only the gateways
/// replaced (TS-005).
/// </summary>
public sealed class LoanEndpointsTests
{
    [Fact]
    public async Task Lends_the_book_and_answers_201_with_the_loan_and_the_trimmed_barcode_reaches_koha()
    {
        var koha = new FakeLoanGateways();
        await using var factory = HostWith(koha);

        using var response = await LendAsync(factory, "42", """{"barcode":"  MO-0001 ","other":1}""");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                { "itemId": "232", "bibliographicRecordId": "233", "barcode": "MO-0001", "title": "The Little Prince",
                  "checkoutDate": "2026-12-09", "dueDate": "2099-12-23", "overdue": false }
                """),
            body), body?.ToJsonString());
        Assert.Equal(42, koha.LastMemberId!.Value);
        Assert.Equal("MO-0001", koha.LastBarcode!.Value);
    }

    [Fact]
    public async Task Lists_the_loans_in_order_with_null_for_a_missing_barcode_or_title_and_overdue_from_the_backend()
    {
        var koha = new FakeLoanGateways
        {
            Loans = ListMemberLoansGatewayResult.Listed(
            [
                FakeLoanGateways.Loan(232, "2020-01-01T09:00:00+08:00", "2020-01-15T23:59:00+08:00", barcode: null, title: null),
                FakeLoanGateways.Loan(300, "2099-01-02T10:00:00+08:00", "2099-01-16T23:59:00+08:00"),
            ]),
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/members/77/loans", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                {
                  "loans": [
                    { "itemId": "300", "bibliographicRecordId": "301", "barcode": "MO-0001", "title": "The Little Prince",
                      "checkoutDate": "2099-01-02", "dueDate": "2099-01-16", "overdue": false },
                    { "itemId": "232", "bibliographicRecordId": "233", "barcode": null, "title": null,
                      "checkoutDate": "2020-01-01", "dueDate": "2020-01-15", "overdue": true }
                  ]
                }
                """),
            body), body?.ToJsonString());
        Assert.Equal(77, koha.LastMemberId!.Value);
    }

    [Fact]
    public async Task Lists_no_loans_as_an_empty_list()
    {
        await using var factory = HostWith(new FakeLoanGateways());

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/members/42/loans", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("""{"loans":[]}""", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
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

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/members/42/loans") { Content = content };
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

        using var response = await LendAsync(factory, "42", $$"""{"barcode":"{{barcode}}"}""");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.BadRequest, "loans.invalid_barcode", "Invalid barcode", "Scan or type a barcode of 1 to 32 characters.");
        Assert.Equal(0, koha.Calls);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    public async Task Returns_400_invalid_identifier_for_an_invalid_member_id_without_calling_koha(string method)
    {
        var koha = new FakeLoanGateways();
        await using var factory = HostWith(koha);
        using var request = new HttpRequestMessage(new HttpMethod(method), "/api/v1/members/007/loans")
        {
            Content = method == "POST" ? new StringContent("""{"barcode":"MO-0001"}""", Encoding.UTF8, "application/json") : null,
        };

        using var response = await factory.CreateStaffClient().SendAsync(request, TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "members.invalid_identifier",
            "Invalid member identifier",
            "The member identifier must be a valid positive identifier.");
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Rule_007_2_returns_404_member_not_found_for_either_route()
    {
        await using var lend = HostWith(new FakeLoanGateways { Member = GetMemberGatewayResult.Failed(GetMemberOutcome.NotFound) });
        await using var list = HostWith(new FakeLoanGateways { Loans = ListMemberLoansGatewayResult.Failed(ListMemberLoansOutcome.MemberNotFound) });

        using var lent = await LendAsync(lend, "42", """{"barcode":"MO-0001"}""");
        using var listed = await list.CreateStaffClient().GetAsync("/api/v1/members/42/loans", TestContext.Current.CancellationToken);

        foreach (var response in new[] { lent, listed })
        {
            await ProblemAssert.HasShapeAsync(
                response, HttpStatusCode.NotFound, "members.not_found", "Member not found", "No member was found with identifier 42.");
        }
    }

    [Fact]
    public async Task Returns_404_book_not_found_with_the_trimmed_barcode()
    {
        await using var factory = HostWith(new FakeLoanGateways { Lend = LendBookGatewayResult.Failed(LendBookOutcome.ItemNotFound) });

        using var response = await LendAsync(factory, "42", """{"barcode":" MO-9999 "}""");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.NotFound, "loans.item_not_found", "Book not found", "No book has the barcode MO-9999.");
    }

    public static TheoryData<LendBookOutcome, string, string, string> Refusals => new()
    {
        { LendBookOutcome.AlreadyOnLoan, "loans.already_on_loan", "Already on loan", "This book is already on loan to this member." },
        { LendBookOutcome.MemberExpired, "loans.member_expired", "Membership expired", "This member's membership has expired, so the member cannot borrow." },
        { LendBookOutcome.MemberBlocked, "loans.member_blocked", "Member cannot borrow", "Koha does not allow this member to borrow now, for example because of overdue books or a restriction." },
        { LendBookOutcome.MemberOwes, "loans.member_owes", "Member owes money", "This member owes more than Koha allows for borrowing." },
        { LendBookOutcome.TooMany, "loans.too_many", "Book limit reached", "This member already has as many books as the member type allows." },
        { LendBookOutcome.OnLoanToAnother, "loans.on_loan_to_another", "On loan to another member", "This book is on loan to another member. Record its return first." },
        { LendBookOutcome.Reserved, "loans.reserved", "Reserved", "This book is reserved for another member." },
        { LendBookOutcome.NotForLoan, "loans.not_for_loan", "Not for loan", "This book cannot be lent: Koha marks it as not for loan, withdrawn, or lost." },
    };

    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task Rule_007_4_returns_409_with_the_title_and_detail_of_each_refusal(LendBookOutcome outcome, string code, string title, string detail)
    {
        await using var factory = HostWith(new FakeLoanGateways { Lend = LendBookGatewayResult.Failed(outcome) });

        using var response = await LendAsync(factory, "42", """{"barcode":"MO-0001"}""");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.Conflict, code, title, detail);
    }

    [Fact]
    public async Task Rule_007_4_a_refusal_for_another_reason_names_kohas_codes()
    {
        await using var factory = HostWith(new FakeLoanGateways { Lend = LendBookGatewayResult.Refused(["AGE_RESTRICTION", "BIBLIO_ALREADY_ISSUED"]) });

        using var response = await LendAsync(factory, "42", """{"barcode":"MO-0001"}""");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.Conflict,
            "loans.refused",
            "Loan refused",
            "Koha does not allow this loan (AGE_RESTRICTION, BIBLIO_ALREADY_ISSUED). Tell the maintainer.");
    }

    [Fact]
    public async Task Rule_007_6_a_refusal_without_codes_says_no_reason_given()
    {
        await using var factory = HostWith(new FakeLoanGateways { Lend = LendBookGatewayResult.Refused([]) });

        using var response = await LendAsync(factory, "42", """{"barcode":"MO-0001"}""");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.Conflict,
            "loans.refused",
            "Loan refused",
            "Koha does not allow this loan (no reason given). Tell the maintainer.");
    }

    [Theory]
    [InlineData(LendBookOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(LendBookOutcome.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData(LendBookOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Rule_007_10_masks_each_koha_failure_of_the_loan_and_logs_the_operation(LendBookOutcome outcome, HttpStatusCode status)
    {
        await using var factory = HostWith(new FakeLoanGateways { Lend = LendBookGatewayResult.Failed(outcome) });

        using var response = await LendAsync(factory, "42", """{"barcode":"MO-0001"}""");

        await ProblemAssert.IsMaskedAsync(response, status);
        Assert.Contains(factory.Logs.Entries, entry => entry.Level == LogLevel.Error && entry.Message.Contains("loans.lend", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(ListMemberLoansOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(ListMemberLoansOutcome.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData(ListMemberLoansOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Rule_007_10_masks_each_koha_failure_of_the_list_and_logs_the_operation(ListMemberLoansOutcome outcome, HttpStatusCode status)
    {
        await using var factory = HostWith(new FakeLoanGateways { Loans = ListMemberLoansGatewayResult.Failed(outcome) });

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/members/42/loans", TestContext.Current.CancellationToken);

        await ProblemAssert.IsMaskedAsync(response, status);
        Assert.Contains(factory.Logs.Entries, entry => entry.Level == LogLevel.Error && entry.Message.Contains("loans.list", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Refuses_a_request_without_staff_sign_in_without_calling_koha()
    {
        var koha = new FakeLoanGateways();
        await using var factory = HostWith(koha);
        using var content = new StringContent("""{"barcode":"MO-0001"}""", Encoding.UTF8, "application/json");

        using var lent = await factory.CreateClient().PostAsync("/api/v1/members/42/loans", content, TestContext.Current.CancellationToken);
        using var listed = await factory.CreateClient().GetAsync("/api/v1/members/42/loans", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, lent.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, listed.StatusCode);
        Assert.Equal(0, koha.Calls);
    }

    private static ApiTestHostFactory HostWith(FakeLoanGateways koha) =>
        new(services =>
        {
            services.RemoveAll<IGetMemberGateway>();
            services.RemoveAll<ILendBookGateway>();
            services.RemoveAll<IListMemberLoansGateway>();
            services.AddSingleton<IGetMemberGateway>(koha);
            services.AddSingleton<ILendBookGateway>(koha);
            services.AddSingleton<IListMemberLoansGateway>(koha);
        });

    private static Task<HttpResponseMessage> LendAsync(ApiTestHostFactory factory, string id, string body)
    {
        var content = new StringContent(body, Encoding.UTF8, "application/json");
        return factory.CreateStaffClient().PostAsync($"/api/v1/members/{id}/loans", content, TestContext.Current.CancellationToken);
    }
}
