using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Minioasis.Api.Tests.Fines.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Notices.Abstractions;
using Minioasis.Application.Notices.Models;
using Minioasis.Application.Patrons.Abstractions;
using System.Globalization;
using System.Net;
using System.Text;
using Xunit;

namespace Minioasis.Api.Tests.Fines.Endpoints;

/// <summary>
/// <c>correctCharge</c> and <c>correctCredit</c> through the real endpoints, mappers, and use cases, with only the
/// gateways replaced (brief 061, part 3; TS-005).
/// </summary>
public sealed class CorrectionEndpointsTests
{
    private const string Reason = "Mei Ling 没有还";
    private const string ChargeRoute = "/api/v1/patrons/42/fines/charges/15/correction";
    private const string CreditRoute = "/api/v1/patrons/42/fines/credits/16/correction";
    private const string ChargeBody = $$"""{"reason":"{{Reason}}"}""";
    private const string CreditBody = $$"""{"reason":"{{Reason}}","amount":12.50,"correctable":30}""";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Both corrections answer 204, send no notice (rule 6), and log neither the reason nor the patron's name.</summary>
    [Fact]
    public async Task Both_corrections_answer_204_reach_koha_with_the_note_and_send_no_notice_and_log_no_reason()
    {
        var koha = Koha();
        var notices = new SilentNotices();
        await using var factory = HostWith(koha, notices);

        using var charge = await PostAsync(factory, ChargeRoute, ChargeBody);
        using var credit = await PostAsync(factory, CreditRoute, CreditBody);

        Assert.Equal((HttpStatusCode.NoContent, HttpStatusCode.NoContent), (charge.StatusCode, credit.StatusCode));
        Assert.Equal(
            [
                $"charge DEPOSIT 30 [Corrects entry 15: {Reason}]",
                $"credit OUT_REVERSED 30 for 458 [Corrects entry 15: {Reason}]",
                $"charge PAYMENT_REVERSED 12.50 [Corrects entry 16: {Reason}]",
            ],
            koha.Entries);
        Assert.Equal(42, koha.LastPatronId!.Value);
        Assert.Equal(0, notices.Sent);
        AssertNothingPersonalIsLogged(factory);
    }

    [Theory]
    [InlineData(ChargeRoute, "{}")]
    [InlineData(ChargeRoute, """{"reason":" "}""")]
    [InlineData(ChargeRoute, """{"reason":5}""")]
    [InlineData(ChargeRoute, """{"reason":"Wrong","amount":5}""")]
    [InlineData(CreditRoute, """{"reason":"Wrong","amount":5}""")]
    [InlineData(CreditRoute, """{"reason":"Wrong","correctable":5}""")]
    [InlineData(CreditRoute, """{"amount":5,"correctable":5}""")]
    [InlineData(CreditRoute, """{"reason":"Wrong","amount":"5","correctable":5}""")]
    [InlineData(CreditRoute, """{"reason":"Wrong","amount":5.001,"correctable":30}""")]
    [InlineData(CreditRoute, """{"reason":"Wrong","amount":5,"correctable":5,"other":1}""")]
    public async Task An_invalid_body_answers_400_without_calling_koha(string route, string body)
    {
        var koha = Koha();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, route, body);

        await ProblemAssert.IsInvalidRequestAsync(response);
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task An_entry_that_the_patron_does_not_have_answers_404()
    {
        await using var factory = HostWith(new FakeFinesGateways());

        using var charge = await PostAsync(factory, ChargeRoute, ChargeBody);
        using var credit = await PostAsync(factory, CreditRoute, CreditBody);

        await ProblemAssert.HasShapeAsync(
            charge, HttpStatusCode.NotFound, "fines.charge_not_found", "Charge not found", "This patron has no such charge.");
        await ProblemAssert.HasShapeAsync(
            credit, HttpStatusCode.NotFound, "fines.credit_not_found", "Entry not found", "This patron has no such payment or waiver.");
    }

    [Fact]
    public async Task An_entry_that_cannot_be_corrected_and_a_changed_amount_answer_409_and_write_nothing()
    {
        var koha = Koha();
        koha.LedgerCharges =
        [
            HandBack(),
            HandBack() with { Id = 17, DebitType = "DEPOSIT", Note = "Corrects entry 15: Wrong" },
            HandBack() with { Id = 18, DebitType = "PAYMENT_REVERSED", Amount = 10m, Note = "Corrects entry 16: Wrong" },
        ];
        await using var factory = HostWith(koha);

        using var charge = await PostAsync(factory, ChargeRoute, ChargeBody);
        using var credit = await PostAsync(factory, CreditRoute, CreditBody);

        await ProblemAssert.HasShapeAsync(
            charge, HttpStatusCode.Conflict, "fines.not_correctable", "Cannot be corrected", "This entry cannot be corrected, or it was corrected already.");
        await ProblemAssert.HasShapeAsync(
            credit, HttpStatusCode.Conflict, "fines.correction_changed", "Amount changed", "20.00 of this entry can still be corrected. Check the entries.");
        Assert.Empty(koha.Entries);
    }

    [Fact]
    public async Task A_failed_second_write_is_masked_and_logs_no_reason()
    {
        var koha = Koha();
        koha.CorrectionFailure = KohaFailure.Unavailable();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, ChargeRoute, ChargeBody);

        await ProblemAssert.IsMaskedAsync(response, HttpStatusCode.ServiceUnavailable);
        Assert.Equal(2, koha.Entries.Count);
        AssertNothingPersonalIsLogged(factory);
    }

    [Theory]
    [InlineData(ChargeRoute, ChargeBody, "/15/")]
    [InlineData(CreditRoute, CreditBody, "/16/")]
    public async Task Both_routes_refuse_invalid_numbers_and_a_request_without_staff_sign_in(string route, string body, string entry)
    {
        var koha = Koha();
        await using var factory = HostWith(koha);

        using var patron = await PostAsync(factory, route.Replace("/42/", "/0/", StringComparison.Ordinal), body);
        using var line = await PostAsync(factory, route.Replace(entry, "/x/", StringComparison.Ordinal), body);
        using var content = new StringContent(body, Encoding.UTF8, "application/json");
        using var anonymous = await factory.CreateClient().PostAsync(route, content, Token);

        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest), (patron.StatusCode, line.StatusCode));
        Assert.Contains("\"code\":\"patrons.invalid_identifier\"", await patron.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
        Assert.Contains("\"code\":\"fines.invalid_identifier\"", await line.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(0, koha.Calls);
    }

    private static void AssertNothingPersonalIsLogged(ApiTestHostFactory factory) =>
        Assert.DoesNotContain(
            factory.Logs.Entries,
            entry => entry.Message.Contains("没有还", StringComparison.Ordinal) || entry.Message.Contains("Mei Ling", StringComparison.Ordinal));

    private static AccountCharge HandBack() => FakeFinesGateways.ChargeOf(15, 0m) with { DebitType = "DEPOSIT_OUT", Amount = 30m };

    /// <summary>A patron with a settled hand-back of 30, number 15, and a payment of 30, number 16.</summary>
    private static FakeFinesGateways Koha() => new()
    {
        Held = 50m,
        Account = new PatronAccount(0m, 0m, 0m, []),
        Charge = HandBack(),
        LedgerCharges = [HandBack()],
        Credit = new AccountCredit(16, DateTimeOffset.Parse("2026-12-11T10:08:42+08:00", CultureInfo.InvariantCulture), "PAYMENT", 30m, Note: null),
    };

    private static ApiTestHostFactory HostWith(FakeFinesGateways koha, SilentNotices? notices = null) =>
        new(services =>
        {
            services.RemoveAll<IGetPatronGateway>();
            services.RemoveAll<IListPatronCategoriesGateway>();
            services.RemoveAll<IPatronAccountGateway>();
            services.AddSingleton<IGetPatronGateway>(koha);
            services.AddSingleton<IListPatronCategoriesGateway>(koha);
            services.AddSingleton<IPatronAccountGateway>(koha);
            services.RemoveAll<IPatronNoticeGateway>();
            services.AddSingleton<IPatronNoticeGateway>(notices ?? new SilentNotices());
        });

    private static Task<HttpResponseMessage> PostAsync(ApiTestHostFactory factory, string route, string body) =>
        factory.CreateStaffClient().PostAsync(route, new StringContent(body, Encoding.UTF8, "application/json"), Token);

    /// <summary>Counts the notices that would be sent to patrons.</summary>
    private sealed class SilentNotices : IPatronNoticeGateway
    {
        public int Sent
        {
            get; private set;
        }

        public void Send(IReadOnlyList<PatronNotice> notices) => Sent += notices.Count;
    }
}
