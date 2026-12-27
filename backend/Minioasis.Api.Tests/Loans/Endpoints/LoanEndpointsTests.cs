using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Minioasis.Api.Tests.Loans.TestDoubles;
using Minioasis.Api.Tests.Patrons.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Shared.Errors;
using System.Globalization;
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

        using var response = await CheckOutAsync(factory, "42", """{"barcode":"  MO-0001 "}""");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                { "itemId": "232", "bibliographicRecordId": "233", "barcode": "MO-0001", "title": "The Little Prince",
                  "checkoutDate": "2026-12-09T00:21:46+08:00", "dueDate": "2099-12-23", "overdue": false, "renewals": 0, "lost": false, "lostCharge": null }
                """),
            body), body?.ToJsonString());
        Assert.Equal(42, koha.LastPatronId!.Value);
        Assert.Equal("MO-0001", koha.LastBarcode!.Value);
    }

    [Fact]
    public async Task Lists_the_loans_in_order_with_null_for_a_missing_barcode_or_title_and_overdue_and_the_lost_charge_from_the_backend()
    {
        var koha = new FakeLoanGateways
        {
            Loans =
            [
                FakeLoanGateways.Loan(232, "2020-01-01T09:00:00+08:00", "2020-01-15T23:59:00+08:00", barcode: null, title: null),
                FakeLoanGateways.Loan(300, "2099-01-02T10:00:00+08:00", "2099-01-16T23:59:00+08:00", renewals: 2, price: 45.9m),
            ],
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
                      "checkoutDate": "2099-01-02T10:00:00+08:00", "dueDate": "2099-01-16", "overdue": false, "renewals": 2, "lost": false, "lostCharge": 91.8 },
                    { "itemId": "232", "bibliographicRecordId": "233", "barcode": null, "title": null,
                      "checkoutDate": "2020-01-01T09:00:00+08:00", "dueDate": "2020-01-15", "overdue": true, "renewals": 0, "lost": false, "lostCharge": null }
                  ],
                  "renewalsAllowed": 2
                }
                """),
            body), body?.ToJsonString());
        Assert.Equal(77, koha.LastPatronId!.Value);
        Assert.Equal("M3", koha.LastPatronTypeCode);
    }

    [Fact]
    public async Task Rule_051_4_a_late_copy_without_a_price_counts_as_lost_when_its_fine_reaches_the_cap_of_the_patrons_type()
    {
        var koha = new FakeLoanGateways
        {
            Loans = [FakeLoanGateways.Loan(232, "2020-01-01T09:00:00+08:00", "2020-01-15T23:59:00+08:00")],
            Rules = [new PatronTypeRuleEntry("M3", new StoredPatronTypeLimits(3, 21, 2, 14, 0.5m, 5, 3, FineCap: 16.67m))],
        };
        var standing = new FakeStandingGateways
        {
            UnreturnedFines =
            [
                new AccountCharge(153, DateTimeOffset.Parse("2020-01-20T00:05:00+08:00", CultureInfo.InvariantCulture), "OVERDUE", 232, null, null, null, 16.67m, 16.67m, "UNRETURNED", 5232),
            ],
        };
        await using var factory = HostWith(koha, standing);

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/77/loans", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var loan = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!["loans"]![0]!;
        Assert.Equal((true, true), (loan["overdue"]!.GetValue<bool>(), loan["lost"]!.GetValue<bool>()));
    }

    [Fact]
    public async Task Rule_021_10_lists_null_renewals_when_koha_holds_no_usable_number()
    {
        await using var factory = HostWith(new FakeLoanGateways { RenewalsAllowed = null });

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/loans", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("""{"loans":[],"renewalsAllowed":null}""", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Lists_no_loans_as_an_empty_list()
    {
        await using var factory = HostWith(new FakeLoanGateways());

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/loans", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("""{"loans":[],"renewalsAllowed":2}""", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    public static TheoryData<string, string?, string?> RefusedBodies => new()
    {
        { "barcode missing", """{"code":"MO-0001"}""", "application/json" },
        { "barcode null", """{"barcode":null}""", "application/json" },
        { "checkOutAnyway text", """{"barcode":"MO-0001","checkOutAnyway":"true"}""", "application/json" },
        { "checkOutAnyway number", """{"barcode":"MO-0001","checkOutAnyway":1}""", "application/json" },
        { "checkOutAnyway null", """{"barcode":"MO-0001","checkOutAnyway":null}""", "application/json" },
        { "checkOutAnyway object", """{"barcode":"MO-0001","checkOutAnyway":{}}""", "application/json" },
    };

    [Theory]
    [MemberData(nameof(RefusedBodies))]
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

        await ProblemAssert.IsInvalidRequestAsync(response);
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
        await using var checkOut = HostWith(new FakeLoanGateways { Patron = null });
        await using var list = HostWith(new FakeLoanGateways { Loans = null });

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
        { CheckOutBookOutcome.PatronExpired, "loans.patron_expired", "Membership expired", "This patron's membership has expired, so the patron cannot check out books." },
        { CheckOutBookOutcome.PatronBlocked, "loans.patron_blocked", "Patron cannot check out", "This patron cannot check out books now, for example because of overdue books or a restriction." },
        { CheckOutBookOutcome.PatronOwes, "loans.patron_owes", "Patron owes money", "This patron owes more than the library allows for checking out books." },
        { CheckOutBookOutcome.TooMany, "loans.too_many", "Book limit reached", "This patron already has as many books as the patron type allows." },
        { CheckOutBookOutcome.OnLoanToAnother, "loans.on_loan_to_another", "On loan to another patron", "This book is on loan to another patron. Check it in first." },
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
    public async Task Rule_030_3_a_terminated_patron_gets_409_terminated()
    {
        var koha = new FakeLoanGateways
        {
            Patron = new GetPatronResponse(
                "42", "1043", "Mei Ling", "Tan", null, "2026-12-04", "2027-12-04", "M3", PatronGender.Female,
                null, null, null, null, null, null, null, null, null, null, Expired: false,
                Termination: new PatronTermination(new DateOnly(2026, 11, 1), TerminationReason.RulesBroken)),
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

    [Fact]
    public async Task Rule_045_3_check_out_anyway_puts_a_copy_set_aside_back_in_the_queue_and_answers_201_with_the_loan()
    {
        var koha = new FakeLoanGateways();
        koha.Availabilities.Enqueue(CheckOutAvailabilityGatewayResult.SetAsideForAnother(Reservation(7)));
        koha.Availabilities.Enqueue(CheckOutAvailabilityGatewayResult.ReservedForAnother("token-2"));
        await using var factory = HostWith(koha);

        using var response = await CheckOutAsync(factory, "42", """{"barcode":" MO-0001 ","checkOutAnyway":true}""");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("232", body!["itemId"]!.GetValue<string>());
        Assert.Equal(
            ["find MO-0001", "availability 42 232", "put back 7", "availability 42 232", "check out 42 232 token-2"],
            koha.AnywayCalls);
    }

    [Theory]
    [InlineData("""{"barcode":"MO-0001"}""")]
    [InlineData("""{"barcode":"MO-0001","checkOutAnyway":false}""")]
    public async Task Rule_045_1_without_check_out_anyway_the_loan_of_brief_007_is_made(string requestBody)
    {
        var koha = new FakeLoanGateways { CheckOut = CheckOutBookGatewayResult.Failed(CheckOutBookOutcome.Reserved) };
        await using var factory = HostWith(koha);

        using var response = await CheckOutAsync(factory, "42", requestBody);

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.Conflict, "loans.reserved", "Reserved", "This book is reserved for another patron.");
        Assert.DoesNotContain(koha.AnywayCalls, call => call.StartsWith("put back", StringComparison.Ordinal) || call.StartsWith("check out", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Rule_045_6_a_spare_copy_on_the_shelf_is_checked_out_without_check_out_anyway()
    {
        var koha = new FakeLoanGateways
        {
            CheckOut = CheckOutBookGatewayResult.Failed(CheckOutBookOutcome.Reserved),
            ConfirmedCheckOut = CheckOutBookGatewayResult.CheckedOut(FakeLoanGateways.Loan(232, "2026-12-09T00:21:46+08:00", "2099-12-23T23:59:00+08:00")),
            ShelfCopies = new TitleCopies("The Little Prince", [ShelfCopy(232), ShelfCopy(234)]),
            ShelfReservations =
            [
                new StoredReservation(
                    Reservation(7), PatronId.TryCreate(8, out var other) ? other : throw new InvalidOperationException(), 233, null,
                    new DateOnly(2026, 12, 20), null, 1, null, null, null, Suspended: false),
            ],
        };
        koha.Availabilities.Enqueue(CheckOutAvailabilityGatewayResult.ReservedForAnother("token-6"));
        await using var factory = HostWith(koha);

        using var response = await CheckOutAsync(factory, "42", """{"barcode":"MO-0001"}""");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(
            ["find MO-0001", "availability 42 232", "copies 233", "reservations 233", "check out 42 232 token-6"],
            koha.AnywayCalls);
    }

    [Fact]
    public async Task Rule_045_3_a_copy_still_set_aside_after_the_put_back_answers_409_reserved()
    {
        var koha = new FakeLoanGateways();
        koha.Availabilities.Enqueue(CheckOutAvailabilityGatewayResult.SetAsideForAnother(Reservation(7)));
        koha.Availabilities.Enqueue(CheckOutAvailabilityGatewayResult.SetAsideForAnother(Reservation(7)));
        await using var factory = HostWith(koha);

        using var response = await CheckOutAsync(factory, "42", """{"barcode":"MO-0001","checkOutAnyway":true}""");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.Conflict, "loans.reserved", "Reserved", "This book is reserved for another patron.");
        Assert.DoesNotContain(koha.AnywayCalls, call => call.StartsWith("check out", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Rule_045_2_another_reason_answers_its_409_and_nothing_is_written()
    {
        var koha = new FakeLoanGateways();
        koha.Availabilities.Enqueue(CheckOutAvailabilityGatewayResult.Blocked(CheckOutBookGatewayResult.Failed(CheckOutBookOutcome.PatronExpired)));
        await using var factory = HostWith(koha);

        using var response = await CheckOutAsync(factory, "42", """{"barcode":"MO-0001","checkOutAnyway":true}""");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.Conflict, "loans.patron_expired", "Membership expired", "This patron's membership has expired, so the patron cannot check out books.");
        Assert.Equal(["find MO-0001", "availability 42 232"], koha.AnywayCalls);
    }

    [Fact]
    public async Task Part_045_5_a_failure_of_koha_after_the_put_back_is_masked_and_no_write_is_repeated()
    {
        var koha = new FakeLoanGateways
        {
            AnywayCheckOutFailure = new KohaFailedException(KohaErrorDefinitions.Unavailable, "Koha addCheckout answered with status 503."),
        };
        koha.Availabilities.Enqueue(CheckOutAvailabilityGatewayResult.SetAsideForAnother(Reservation(7)));
        koha.Availabilities.Enqueue(CheckOutAvailabilityGatewayResult.ReservedForAnother("token-2"));
        await using var factory = HostWith(koha);

        using var response = await CheckOutAsync(factory, "42", """{"barcode":"MO-0001","checkOutAnyway":true}""");

        await ProblemAssert.IsMaskedAsync(response, HttpStatusCode.ServiceUnavailable);
        Assert.Single(koha.AnywayCalls, call => call.StartsWith("put back", StringComparison.Ordinal));
        Assert.Single(koha.AnywayCalls, call => call.StartsWith("check out", StringComparison.Ordinal));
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
            services.RemoveAll<ICheckOutAnywayGateway>();
            services.RemoveAll<ITitleShelfGateway>();
            services.RemoveAll<IListPatronLoansGateway>();
            services.RemoveAll<IGetRenewalsAllowedGateway>();
            services.RemoveAll<IListPatronTypeLimitsGateway>();
            services.AddSingleton<IGetPatronGateway>(koha);
            services.AddSingleton<ICheckOutBookGateway>(koha);
            services.AddSingleton<ICheckOutAnywayGateway>(koha);
            services.AddSingleton<ITitleShelfGateway>(koha);
            services.AddSingleton<IListPatronLoansGateway>(koha);
            services.AddSingleton<IGetRenewalsAllowedGateway>(koha);
            services.AddSingleton<IListPatronTypeLimitsGateway>(koha);
            services.AddStanding(standing ?? new());
        });

    private static TitleCopy ShelfCopy(int itemId) =>
        new(ItemId.TryCreate(itemId, out var id) ? id : throw new InvalidOperationException(), 0, 0, 0, CheckedOut: false, $"MO-{itemId}");

    private static ReservationId Reservation(int value) =>
        ReservationId.TryCreate(value, out var reservationId) ? reservationId : throw new ArgumentOutOfRangeException(nameof(value));

    private static Task<HttpResponseMessage> CheckOutAsync(ApiTestHostFactory factory, string id, string body)
    {
        var content = new StringContent(body, Encoding.UTF8, "application/json");
        return factory.CreateStaffClient().PostAsync($"/api/v1/patrons/{id}/loans", content, TestContext.Current.CancellationToken);
    }
}
