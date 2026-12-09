using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Members.Models;
using Minioasis.Koha.Authentication.Exceptions;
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
/// Lends a book in Koha with three requests: <c>listItems</c> finds the item by its exact barcode,
/// <c>availabilityCheckouts</c> asks whether the loan is allowed, and only then <c>addCheckout</c> makes the one write
/// (brief 007, part 3, rules 3 to 6). The write is sent one time and is never repeated (part 5; EX-010). Koha's
/// answers are translated into outcomes here (ER-010).
/// </summary>
/// <remarks>
/// The requests are built here and not by the generated clients, for three reasons. The generated <c>listItems</c>
/// cannot send <c>x-koha-embed</c>, which <c>backend/nswag.json</c> excludes. The generated <c>Checkout</c> type reads
/// Koha's date-times as <see cref="DateTime"/>, which converts them to the server's time zone, against rule 7. And the
/// generated <c>addCheckout</c> would send every property of <c>Checkout</c>, with default values, where Koha needs only
/// the item and the patron. The paths, methods, parameters, and fields come from <c>listItems</c> in
/// <c>contracts/items.openapi.json</c> and from <c>availabilityCheckouts</c> and <c>addCheckout</c> in
/// <c>contracts/checkouts.openapi.json</c> (EX-001). No log line holds a barcode, a member's name, or Koha's
/// availability answer, which names the member who has the book (part 3, "Patron data").
/// </remarks>
internal sealed partial class KohaLendBookAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaLendBookAdapter> logger) : ILendBookGateway
{
    private const string ListItems = "listItems";
    private const string Availability = "availabilityCheckouts";
    private const string AddCheckout = "addCheckout";

    /// <summary>
    /// The table of rule 4, in its order: the first row with one of Koha's codes gives the outcome. A loan with codes
    /// of no row is <see cref="LendBookOutcome.Refused"/>.
    /// </summary>
    private static readonly IReadOnlyList<(LendBookOutcome Outcome, string[] Codes)> RefusalTable =
    [
        (LendBookOutcome.AlreadyOnLoan, ["RENEW_ISSUE", "NO_MORE_RENEWALS"]),
        (LendBookOutcome.MemberExpired, ["EXPIRED"]),
        (LendBookOutcome.MemberBlocked, ["DEBARRED", "USERBLOCKEDOVERDUE", "USERBLOCKEDNOENDDATE", "USERBLOCKEDWITHENDDATE", "CARD_LOST", "GNA"]),
        (LendBookOutcome.MemberOwes, ["DEBT", "DEBT_GUARANTEES", "DEBT_GUARANTORS", "DEBT_LINKED_ACCOUNTS"]),
        (LendBookOutcome.TooMany, ["TOO_MANY"]),
        (LendBookOutcome.OnLoanToAnother, ["ISSUED_TO_ANOTHER", "RETURN_IMPOSSIBLE"]),
        (LendBookOutcome.Reserved, ["RESERVED", "RESERVE_WAITING", "TRANSFERRED", "PROCESSING", "RECALLED"]),
        (LendBookOutcome.NotForLoan, ["NOT_FOR_LOAN", "NOT_FOR_LOAN_FORCING", "WTHDRAWN", "ITEM_LOST", "RESTRICTED"]),
    ];

    public async Task<LendBookGatewayResult> LendBookAsync(MemberId memberId, Barcode barcode, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(memberId);
        ArgumentNullException.ThrowIfNull(barcode);

        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        var operation = ListItems;
        try
        {
            var lookup = await FindItemAsync(client, barcode, cancellationToken);
            if (lookup.Item is not { } item)
            {
                return lookup.Failure!;
            }

            operation = Availability;
            if (await CheckAvailabilityAsync(client, memberId, item, cancellationToken) is { } refusal)
            {
                return refusal;
            }

            operation = AddCheckout;
            return await CheckOutAsync(client, memberId, item, cancellationToken);
        }
        catch (KohaAuthenticationException)
        {
            return Failed(operation, KohaFailure.AuthenticationFailed, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return Failed(operation, KohaFailure.Unavailable, statusCode: null);
        }
        catch (TimeoutException)
        {
            return Failed(operation, KohaFailure.Unavailable, statusCode: null);
        }
    }

    /// <summary>
    /// <c>GET /items?external_id={barcode}&amp;_match=exact</c> with the bibliographic record embedded (rule 3). Without
    /// <c>_match=exact</c>, Koha would match any part of a barcode. No item is <see cref="LendBookOutcome.ItemNotFound"/>;
    /// more than one, or an item that cannot be read, is an invalid response.
    /// </summary>
    private async Task<ItemLookup> FindItemAsync(HttpClient client, Barcode barcode, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(options.Value.ApiBaseAddress, $"items?external_id={Uri.EscapeDataString(barcode.Value)}&_match=exact"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add(KohaLoanJson.EmbedHeader, "biblio");

        using var response = await client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status != 200)
        {
            return new ItemLookup(null, Failed(ListItems, KohaStatusFailureMapper.ToFailure(status), status));
        }

        using var items = await KohaJsonBody.ReadAsync(response, cancellationToken);
        if (items?.RootElement is not { ValueKind: JsonValueKind.Array } list)
        {
            return new ItemLookup(null, Failed(ListItems, KohaFailure.InvalidResponse, status));
        }

        return list.GetArrayLength() switch
        {
            0 => new ItemLookup(null, LendBookGatewayResult.Failed(LendBookOutcome.ItemNotFound)),
            1 when KohaLoanJson.ReadItem(list[0]) is { } item => new ItemLookup(item, null),
            _ => new ItemLookup(null, Failed(ListItems, KohaFailure.InvalidResponse, status)),
        };
    }

    /// <summary>
    /// <c>GET /checkouts/availability</c> (rule 4). Returns <c>null</c> when Koha names no blocker and no confirmation,
    /// and otherwise the refusal. Koha's warnings are ignored.
    /// </summary>
    private async Task<LendBookGatewayResult?> CheckAvailabilityAsync(
        HttpClient client,
        MemberId memberId,
        KohaLoanItem item,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(options.Value.ApiBaseAddress, $"checkouts/availability?patron_id={memberId}&item_id={item.ItemId}"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status != 200)
        {
            return Failed(Availability, KohaStatusFailureMapper.ToFailure(status), status);
        }

        using var availability = await KohaJsonBody.ReadAsync(response, cancellationToken);
        if (Codes(availability) is not { } codes)
        {
            return Failed(Availability, KohaFailure.InvalidResponse, status);
        }

        return codes.Count == 0 ? null : Refusal(codes);
    }

    /// <summary>
    /// <c>POST /checkouts</c> with only the item and the patron, and without a confirmation token (rule 5). A 201 is the
    /// new loan. A 412, a 409, and a 403 whose error text is "Checkout not authorized (…)" are a refusal (rule 6).
    /// </summary>
    private async Task<LendBookGatewayResult> CheckOutAsync(
        HttpClient client,
        MemberId memberId,
        KohaLoanItem item,
        CancellationToken cancellationToken)
    {
        var body = new JsonObject { ["item_id"] = item.ItemId.Value, ["patron_id"] = memberId.Value };
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(options.Value.ApiBaseAddress, "checkouts"))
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
                return ReadLoan(answer, item) is { } loan
                    ? LendBookGatewayResult.Lent(loan)
                    : LentWithoutUsableAnswer(memberId, item);
            case 409 or 412:
                return LendBookGatewayResult.Refused([]);
            case 403 when NotAuthorizedCodes(answer) is { } codes:
                return LendBookGatewayResult.Refused(codes);
            default:
                return Failed(AddCheckout, KohaStatusFailureMapper.ToFailure(status), status);
        }
    }

    /// <summary>
    /// The codes of Koha's availability answer: the keys of <c>blockers</c> and <c>confirms</c> that are codes, sorted.
    /// <c>null</c> when the answer is not an object whose <c>blockers</c> and <c>confirms</c> are objects.
    /// </summary>
    private static List<string>? Codes(JsonDocument? availability)
    {
        if (availability?.RootElement is not { ValueKind: JsonValueKind.Object } root)
        {
            return null;
        }

        var properties = ReadableJson.Properties(root);
        var codes = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var name in (string[])["blockers", "confirms"])
        {
            if (!properties.TryGetValue(name, out var issues) || issues.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            codes.UnionWith(ReadableJson.Properties(issues).Keys.Where(IsCode));
        }

        return [.. codes];
    }

    /// <summary>The outcome of the first row of the table that holds one of the codes, or a refusal with every code.</summary>
    private static LendBookGatewayResult Refusal(IReadOnlyList<string> codes)
    {
        foreach (var (outcome, rowCodes) in RefusalTable)
        {
            if (rowCodes.Any(codes.Contains))
            {
                return LendBookGatewayResult.Failed(outcome);
            }
        }

        return LendBookGatewayResult.Refused(codes);
    }

    /// <summary>
    /// The codes in the parentheses of the error text "Checkout not authorized (…)", sorted, or <c>null</c> when the
    /// answer has another error text, such as Koha's own refusal of the service account.
    /// </summary>
    private static List<string>? NotAuthorizedCodes(JsonDocument? answer)
    {
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Object } root
            || ReadableJson.Text(ReadableJson.Properties(root), "error") is not { } error
            || NotAuthorized().Match(error) is not { Success: true } match)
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
    /// such as the name of the member who has the book (rule 4).
    /// </summary>
    private static bool IsCode(string key) => key.Length > 0 && key.All(character => character is (>= 'A' and <= 'Z') or '_');

    /// <summary>The new loan from Koha's 201: the item as it was found, with Koha's checkout and due date-times.</summary>
    private static CurrentLoan? ReadLoan(JsonDocument? answer, KohaLoanItem item)
    {
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Object } checkout)
        {
            return null;
        }

        var properties = ReadableJson.Properties(checkout);
        return KohaLoanJson.DateTime(properties, "checkout_date") is { } checkedOutAt
            && KohaLoanJson.DateTime(properties, "due_date") is { } dueAt
                ? new CurrentLoan(item.ItemId, item.BibliographicRecordId, item.Barcode, item.Title, checkedOutAt, dueAt)
                : null;
    }

    private LendBookGatewayResult LentWithoutUsableAnswer(MemberId memberId, KohaLoanItem item)
    {
        LogLentWithoutUsableAnswer(item.ItemId.Value, memberId.Value);
        return Failed(AddCheckout, KohaFailure.InvalidResponse, statusCode: 201);
    }

    private LendBookGatewayResult Failed(string operation, KohaFailure failure, int? statusCode)
    {
        LogFailure(operation, KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode);
        return LendBookGatewayResult.Failed(failure switch
        {
            KohaFailure.AuthenticationFailed => LendBookOutcome.AuthenticationFailed,
            KohaFailure.Unavailable => LendBookOutcome.Unavailable,
            _ => LendBookOutcome.InvalidResponse,
        });
    }

    [GeneratedRegex(@"^Checkout not authorized \((.*)\)$", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex NotAuthorized();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha {KohaOperation} failed in loans.lend: {ErrorCode}, Koha status {KohaStatus}.")]
    private partial void LogFailure(string kohaOperation, string errorCode, int? kohaStatus);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha addCheckout answered 201 for item {ItemId} and patron {PatronId} in loans.lend, but the answer " +
            "holds no usable checkout and due date. The book is lent.")]
    private partial void LogLentWithoutUsableAnswer(int itemId, int patronId);

    /// <summary>The item that <c>listItems</c> found, or the result that ends the loan.</summary>
    private sealed record ItemLookup(KohaLoanItem? Item, LendBookGatewayResult? Failure);
}
