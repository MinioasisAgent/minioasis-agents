using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Minioasis.Koha.Loans.Adapters;

/// <summary>
/// Checks out a book in Koha with three requests: <c>listItems</c> finds the item by its exact barcode,
/// <c>availabilityCheckouts</c> asks whether the loan is allowed, and only then <c>addCheckout</c> makes the one write
/// (brief 007, part 3, rules 3 to 6). For "check out anyway" (brief 045, part 3), it offers the same requests one at a
/// time, <c>addCheckout</c> with a confirmation token, and <c>editHold</c>, which puts a reservation back in the queue.
/// Each write is sent one time and is never repeated (brief 007, part 5; brief 045, rule 5; EX-010). Koha's answers are
/// translated here (ER-010).
/// </summary>
/// <remarks>
/// The requests are built by hand and not by the generated clients, for three reasons. The generated <c>listItems</c>
/// cannot send <c>x-koha-embed</c>, which <c>backend/nswag.json</c> excludes, so <see cref="KohaItemByBarcode"/> sends it. A generated <c>Checkout</c> type would read
/// Koha's date-times as <see cref="DateTime"/>, which converts them to the server's time zone, against rule 7. And a
/// generated <c>addCheckout</c> would send every property of <c>Checkout</c>, with default values, where Koha needs only
/// the item and the patron. The paths, methods, parameters, and fields come from <c>listItems</c> in
/// <c>contracts/items.openapi.json</c>, from <c>availabilityCheckouts</c> and <c>addCheckout</c> in
/// <c>contracts/checkouts.openapi.json</c>, and from <c>editHold</c> in <c>contracts/holds.openapi.json</c> (EX-001). No
/// log line holds a barcode, a patron's name, a confirmation token, or Koha's availability answer, which names the
/// patron who has the book or reserved it (brief 007, part 3, "Patron data"; brief 045, part 3).
/// </remarks>
internal sealed partial class KohaCheckOutBookAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaCheckOutBookAdapter> logger) : ICheckOutBookGateway, ICheckOutAnywayGateway
{
    private const string ListItems = "listItems in loans.check_out";
    private const string Availability = "availabilityCheckouts in loans.check_out";
    private const string AddCheckout = "addCheckout in loans.check_out";
    private const string EditHold = "editHold in loans.check_out";

    /// <summary>Koha's code for a reservation of the item for another patron that waits in the queue.</summary>
    private const string Reserved = "RESERVED";

    /// <summary>Koha's code for a reservation of another patron for which the item is set aside.</summary>
    private const string ReserveWaiting = "RESERVE_WAITING";

    /// <summary>
    /// The table of rule 4, in its order: the first row with one of Koha's codes gives the outcome. A loan with codes
    /// of no row is <see cref="CheckOutBookOutcome.Refused"/>.
    /// </summary>
    private static readonly IReadOnlyList<(CheckOutBookOutcome Outcome, string[] Codes)> RefusalTable =
    [
        (CheckOutBookOutcome.AlreadyOnLoan, ["RENEW_ISSUE", "NO_MORE_RENEWALS"]),
        (CheckOutBookOutcome.PatronExpired, ["EXPIRED"]),
        (CheckOutBookOutcome.PatronBlocked, ["DEBARRED", "USERBLOCKEDOVERDUE", "USERBLOCKEDNOENDDATE", "USERBLOCKEDWITHENDDATE", "CARD_LOST", "GNA"]),
        (CheckOutBookOutcome.PatronOwes, ["DEBT", "DEBT_GUARANTEES", "DEBT_GUARANTORS", "DEBT_LINKED_ACCOUNTS"]),
        (CheckOutBookOutcome.TooMany, ["TOO_MANY"]),
        (CheckOutBookOutcome.OnLoanToAnother, ["ISSUED_TO_ANOTHER", "RETURN_IMPOSSIBLE"]),
        (CheckOutBookOutcome.Reserved, [Reserved, ReserveWaiting, "TRANSFERRED", "PROCESSING", "RECALLED"]),
        (CheckOutBookOutcome.NotForLoan, ["NOT_FOR_LOAN", "NOT_FOR_LOAN_FORCING", "WTHDRAWN", "ITEM_LOST", "RESTRICTED"]),
    ];

    public async Task<CheckOutBookGatewayResult> CheckOutBookAsync(PatronId patronId, Barcode barcode, CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        var item = await FindItemAsync(client, barcode, cancellationToken);
        if (item is null)
        {
            return CheckOutBookGatewayResult.Failed(CheckOutBookOutcome.ItemNotFound);
        }

        var availability = await ReadAvailabilityAsync(client, patronId, item.ItemId, cancellationToken);
        return availability.Codes.Count > 0
            ? Refusal(availability.Codes)
            : await CheckOutAsync(client, patronId, item.Copy, confirmationToken: null, cancellationToken);
    }

    public async Task<LoanCopy?> FindCopyAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        var item = await FindItemAsync(httpClientFactory.CreateClient(KohaClientNames.Api), barcode, cancellationToken);
        return item?.Copy;
    }

    /// <summary>
    /// <c>GET /checkouts/availability</c> (brief 045, rule 2). Every code other than <c>RESERVED</c> and
    /// <c>RESERVE_WAITING</c> is a refusal, as brief 007, rule 4, maps it. Otherwise <c>RESERVE_WAITING</c> needs the
    /// <c>reserve_id</c> of the confirmations, a positive JSON number, and <c>RESERVED</c> needs the answer's
    /// <c>confirmation_token</c>, a string that is not empty; without them, the answer cannot be used.
    /// </summary>
    public async Task<CheckOutAvailabilityGatewayResult> CheckAvailabilityAsync(
        PatronId patronId,
        LoanCopy copy,
        CancellationToken cancellationToken)
    {
        var availability = await ReadAvailabilityAsync(
            httpClientFactory.CreateClient(KohaClientNames.Api),
            patronId,
            copy.ItemId,
            cancellationToken);
        var others = new SortedSet<string>(availability.Codes, StringComparer.Ordinal);
        others.ExceptWith([Reserved, ReserveWaiting]);
        if (others.Count > 0)
        {
            return CheckOutAvailabilityGatewayResult.Blocked(Refusal(others));
        }

        if (availability.Codes.Contains(ReserveWaiting))
        {
            return availability.ReservationId is { } reservationId
                ? CheckOutAvailabilityGatewayResult.SetAsideForAnother(reservationId)
                : throw KohaFailures.InvalidAnswer(logger, Availability, 200);
        }

        if (availability.Codes.Contains(Reserved))
        {
            return availability.ConfirmationToken is { } token
                ? CheckOutAvailabilityGatewayResult.ReservedForAnother(token)
                : throw KohaFailures.InvalidAnswer(logger, Availability, 200);
        }

        return CheckOutAvailabilityGatewayResult.Available();
    }

    /// <summary>
    /// <c>PATCH /holds/{hold_id}</c> with exactly <c>{"priority": 1, "expiration_date": null, "item_id": null}</c>
    /// (brief 045, rule 3). Koha's <c>ModReserve</c> then clears the setting aside, removes the item from the
    /// reservation, and makes it first in the queue. A 200 is done; a 404 whose <c>error_code</c> is <c>not_found</c>
    /// means that the reservation no longer exists (rule 5); any other answer is a failure of Koha.
    /// </summary>
    public async Task<bool> PutReservationFirstInQueueAsync(ReservationId reservationId, CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        var body = new JsonObject { ["priority"] = 1, ["expiration_date"] = null, ["item_id"] = null };
        using var request = new HttpRequestMessage(HttpMethod.Patch, new Uri(options.Value.ApiBaseAddress, $"holds/{reservationId}"))
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status == 200)
        {
            logger.LogInformation(
                "Koha {Operation} put reservation {ReservationId} back first in the queue for a loan despite it.",
                EditHold,
                reservationId.Value);
            return true;
        }

        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        return status == 404 && KohaLoanJson.IsNotFound(answer)
            ? false
            : throw KohaFailures.Status(logger, EditHold, status);
    }

    public Task<CheckOutBookGatewayResult> CheckOutAsync(
        PatronId patronId,
        LoanCopy copy,
        string? confirmationToken,
        CancellationToken cancellationToken) =>
        CheckOutAsync(
            httpClientFactory.CreateClient(KohaClientNames.Api),
            patronId,
            copy,
            confirmationToken,
            cancellationToken);

    private Task<KohaLoanItem?> FindItemAsync(HttpClient client, Barcode barcode, CancellationToken cancellationToken) =>
        KohaItemByBarcode.FindAsync(client, options.Value.ApiBaseAddress, barcode, logger, ListItems, cancellationToken);

    /// <summary>
    /// <c>GET /checkouts/availability</c> (brief 007, rule 4). Returns the codes, which are the keys of <c>blockers</c>
    /// and <c>confirms</c> that are codes; the <c>reserve_id</c> of <c>confirms</c> when it is a positive JSON number;
    /// and the <c>confirmation_token</c> when it is a string that is not empty. Koha's warnings are ignored. An answer
    /// that is not an object whose <c>blockers</c> and <c>confirms</c> are objects is an invalid response. Nothing else
    /// of the answer, which names other patrons, is kept.
    /// </summary>
    private async Task<KohaAvailability> ReadAvailabilityAsync(
        HttpClient client,
        PatronId patronId,
        ItemId itemId,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(options.Value.ApiBaseAddress, $"checkouts/availability?patron_id={patronId}&item_id={itemId}"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status != 200)
        {
            throw KohaFailures.Status(logger, Availability, status);
        }

        using var availability = await KohaJsonBody.ReadAsync(response, cancellationToken);
        if (availability?.RootElement is not { ValueKind: JsonValueKind.Object } root)
        {
            throw KohaFailures.InvalidAnswer(logger, Availability, status);
        }

        var codes = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var name in (string[])["blockers", "confirms"])
        {
            if (!root.TryGetProperty(name, out var issues) || issues.ValueKind != JsonValueKind.Object)
            {
                throw KohaFailures.InvalidAnswer(logger, Availability, status);
            }

            codes.UnionWith(issues.EnumerateObject().Select(issue => issue.Name).Where(IsCode));
        }

        var confirms = root.GetProperty("confirms");
        var reservationId = confirms.TryGetProperty("reserve_id", out var reserve)
            && reserve.ValueKind == JsonValueKind.Number
            && reserve.TryGetInt32(out var number)
            && ReservationId.TryCreate(number, out var id)
                ? id
                : null;
        var token = root.TryGetProperty("confirmation_token", out var confirmation)
            && confirmation.ValueKind == JsonValueKind.String
            && confirmation.GetString() is { Length: > 0 } text
                ? text
                : null;
        return new KohaAvailability(codes, reservationId, token);
    }

    /// <summary>
    /// The refusal for Koha's codes (brief 007, rule 4): the first row of <see cref="RefusalTable"/> with one of the
    /// codes gives the outcome, and codes of no row are a refusal with every code.
    /// </summary>
    private static CheckOutBookGatewayResult Refusal(IReadOnlySet<string> codes)
    {
        foreach (var (outcome, rowCodes) in RefusalTable)
        {
            if (rowCodes.Any(codes.Contains))
            {
                return CheckOutBookGatewayResult.Failed(outcome);
            }
        }

        return CheckOutBookGatewayResult.Refused([.. codes]);
    }

    /// <summary>
    /// <c>POST /checkouts</c> with only the item and the patron, and with <c>?confirmation={token}</c> when a token is
    /// given (brief 007, rule 5; brief 045, rule 4). A 201 is the new loan. A 412, a 409, and a 403 whose error text is
    /// "Checkout not authorized (…)" are a refusal (brief 007, rule 6).
    /// </summary>
    private async Task<CheckOutBookGatewayResult> CheckOutAsync(
        HttpClient client,
        PatronId patronId,
        LoanCopy copy,
        string? confirmationToken,
        CancellationToken cancellationToken)
    {
        var path = confirmationToken is null ? "checkouts" : $"checkouts?confirmation={Uri.EscapeDataString(confirmationToken)}";
        var body = new JsonObject { ["item_id"] = copy.ItemId.Value, ["patron_id"] = patronId.Value };
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(options.Value.ApiBaseAddress, path))
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        switch (status)
        {
            case 201:
                if (answer?.RootElement is { ValueKind: JsonValueKind.Object } checkout && KohaLoanJson.Loan(checkout, copy) is { } loan)
                {
                    return CheckOutBookGatewayResult.CheckedOut(loan);
                }

                logger.LogWarning(
                    "Koha addCheckout answered 201 for item {ItemId} and patron {PatronId} in loans.check_out, but the answer " +
                        "holds no usable checkout. The book is checked out.",
                    copy.ItemId.Value,
                    patronId.Value);
                throw KohaFailures.InvalidAnswer(logger, AddCheckout, 201);
            case 409 or 412:
                return CheckOutBookGatewayResult.Refused([]);
            case 403 when NotAuthorizedCodes(answer) is { } codes:
                return CheckOutBookGatewayResult.Refused(codes);
            default:
                throw KohaFailures.Status(logger, AddCheckout, status);
        }
    }

    /// <summary>
    /// The codes in the parentheses of the error text "Checkout not authorized (…)", sorted, or <c>null</c> when the
    /// answer has another error text, such as Koha's own refusal of the service account.
    /// </summary>
    private static List<string>? NotAuthorizedCodes(JsonDocument? answer)
    {
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Object } root
            || !root.TryGetProperty("error", out var error)
            || error.ValueKind != JsonValueKind.String
            || NotAuthorized().Match(error.GetString()!) is not { Success: true } match)
        {
            return null;
        }

        return [.. match.Groups[1].Value
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(IsCode)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];
    }

    /// <summary>
    /// A code is made only of the letters A to Z and the underscore, as in Koha's own <c>add</c>. Other keys hold data,
    /// such as the name of the patron who has the book (rule 4).
    /// </summary>
    private static bool IsCode(string key) => key.Length > 0 && key.All(character => character is (>= 'A' and <= 'Z') or '_');

    [GeneratedRegex(@"^Checkout not authorized \((.*)\)$", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex NotAuthorized();

    /// <summary>What the adapter keeps of Koha's availability answer.</summary>
    private sealed record KohaAvailability(SortedSet<string> Codes, ReservationId? ReservationId, string? ConfirmationToken);
}
