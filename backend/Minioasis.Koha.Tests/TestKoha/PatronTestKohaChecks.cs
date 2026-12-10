using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Requests;
using Minioasis.Application.Shared.Results;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The checks of brief 003 against the test Koha (TS-013): behaviors 1, 9, 10, 13, 14, 21, 23, and 25; of brief
/// 009: rules 4, 5, and 7; and of brief 017: rule 1. They run the use cases of Application with the Koha integration, as Api does. They skip themselves when the five
/// MINIOASIS_TEST_KOHA_* variables are absent, and each check deletes the patrons it creates. The checks of behaviors
/// 1, 9, 10, 13, 14, 21, and 25 need what <c>koha-config.md</c>, section 2, lists. Each demands only what it uses,
/// and fails with a message that names what is missing when the test Koha does not hold it. Run them alone with
/// <c>dotnet test minioasis.slnx --filter "Category=TestKoha"</c>.
/// </summary>
[Trait("Category", "TestKoha")]
public sealed partial class PatronTestKohaChecks
{
    /// <summary>A patron number that the test Koha does not have: the largest valid one.</summary>
    private const int AbsentPatronNumber = int.MaxValue;

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    [Fact]
    public async Task Behavior_003_01_adds_a_patron_with_every_field_and_koha_holds_each_field_as_the_mapping_says()
    {
        using var host = new TestKohaHost(Settings());
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var freeType = await FreeTypeAsync(client);
        var group = await GroupAsync(client);
        var unique = TestKohaPatrons.Unique();
        var request = FullRequest(freeType, group, unique);

        var result = await AddAsync(host, patrons, request);

        Assert.True(result.IsSuccess, $"Expected the patron, got {result.Error?.Definition.Code}.");
        Assert.False(string.IsNullOrEmpty(result.Value.CardNumber));
        Assert.Equal("Mei Ling", result.Value.FirstName);
        Assert.Equal($"MOCHECK{unique}", result.Value.LastName);
        Assert.Equal(0m, result.Value.EnrolmentFee);
        Assert.Equal(EnrolmentFeePayment.None, result.Value.EnrolmentFeePayment);

        var patron = await patrons.GetAsync(int.Parse(result.Value.Id, CultureInfo.InvariantCulture));
        Assert.Equal(result.Value.CardNumber, patron.GetProperty("cardnumber").GetString());
        Assert.Equal("Mei Ling", patron.GetProperty("firstname").GetString());
        Assert.Equal($"MOCHECK{unique}", patron.GetProperty("surname").GetString());
        Assert.Equal("陈美玲", patron.GetProperty("other_name").GetString());
        Assert.Equal("2026-12-04", patron.GetProperty("date_enrolled").GetString());
        Assert.Equal("2027-12-04", patron.GetProperty("expiry_date").GetString());
        Assert.Equal(freeType, patron.GetProperty("category_id").GetString());
        Assert.Equal(group, patron.GetProperty("statistics_1").GetString());
        Assert.Equal("F", patron.GetProperty("gender").GetString());
        Assert.Equal("012-345 6789", patron.GetProperty("phone").GetString());
        Assert.Equal("meiling@example.com", patron.GetProperty("email").GetString());
        Assert.Equal("12 Jalan Example", patron.GetProperty("address").GetString());
        Assert.Equal("Taman Example", patron.GetProperty("address2").GetString());
        Assert.Equal("Kuala Lumpur", patron.GetProperty("city").GetString());
        Assert.Equal("Wilayah Persekutuan", patron.GetProperty("state").GetString());
        Assert.Equal("50000", patron.GetProperty("postal_code").GetString());
        Assert.Equal("Malaysia", patron.GetProperty("country").GetString());
        Assert.Equal("Prefers a phone call.", patron.GetProperty("staff_notes").GetString());
        Assert.Equal(TestKohaHost.LibraryId, patron.GetProperty("library_id").GetString());
        Assert.Matches(UseridPattern(), patron.GetProperty("userid").GetString()!);
        var ic = Assert.Single(
            patron.GetProperty("extended_attributes").EnumerateArray(),
            attribute => attribute.GetProperty("type").GetString() == "IC");
        Assert.Equal(NormalizedIc(unique), ic.GetProperty("value").GetString());

        var create = Assert.Single(host.Api.Exchanges, exchange => exchange.Method == HttpMethod.Post);
        Assert.Equal("1", create.KohaHeaders["x-confirm-not-duplicate"]);
        Assert.False(create.KohaHeaders.ContainsKey("x-koha-override"));
        Assert.DoesNotContain(host.Api.Exchanges, exchange => exchange.Uri.AbsolutePath.EndsWith("/account/credits", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Behavior_003_09_refuses_a_second_patron_with_the_same_ic_and_koha_holds_no_second_patron()
    {
        using var host = new TestKohaHost(Settings());
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var freeType = await FreeTypeAsync(client);
        var group = await GroupAsync(client);
        var unique = TestKohaPatrons.Unique();
        var first = await AddAsync(host, patrons, FullRequest(freeType, group, unique));
        Assert.True(first.IsSuccess, $"Expected the first patron, got {first.Error?.Definition.Code}.");

        var second = FullRequest(freeType, group, unique) with
        {
            LastName = SubmittedField.Of($"MOSECOND{unique}"),
            Ic = SubmittedField.Of($"mo-{unique.ToLowerInvariant()}"),
        };
        var result = await AddAsync(host, patrons, second);

        Assert.False(result.IsSuccess, "Koha accepted a second patron with the same IC.");
        Assert.Equal("patrons.ic_already_registered", result.Error.Definition.Code);
        Assert.Empty(await patrons.FindBySurnameAsync($"MOSECOND{unique}"));
    }

    [Fact]
    public async Task Behavior_003_10_adds_two_patrons_with_the_same_names_of_255_characters_and_different_ics()
    {
        using var host = new TestKohaHost(Settings());
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var freeType = await FreeTypeAsync(client);
        var group = await GroupAsync(client);
        var unique = TestKohaPatrons.Unique();
        var firstName = new string('M', 255 - unique.Length) + unique;
        var lastName = "MO" + new string('T', 253 - unique.Length) + unique;

        var results = new List<ApplicationResult<AddPatronResponse>>();
        foreach (var suffix in new[] { "A", "B" })
        {
            var request = RequiredRequest(freeType, group, unique + suffix) with
            {
                FirstName = SubmittedField.Of(firstName),
                LastName = SubmittedField.Of(lastName),
            };
            results.Add(await AddAsync(host, patrons, request));
        }

        Assert.All(results, result => Assert.True(result.IsSuccess, $"Expected the patron, got {result.Error?.Definition.Code}."));
        Assert.NotEqual(results[0].Value!.Id, results[1].Value!.Id);
        Assert.Equal(2, (await patrons.FindBySurnameAsync(lastName)).Count);
    }

    [Fact]
    public async Task Behavior_003_13_lists_the_categories_that_are_not_staff_and_refuses_a_staff_category_as_patron_type()
    {
        using var host = new TestKohaHost(Settings());
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var categories = await ListRawAsync(client, "patron_categories?_per_page=-1");
        var expected = categories
            .Where(category => category.GetProperty("category_type").GetString() != "S")
            .Select(category => category.GetProperty("patron_category_id").GetString())
            .Order(StringComparer.Ordinal)
            .ToList();

        var before = host.Api.Exchanges.Count;
        var result = await host.Resolve<IListPatronTypesUseCase>().ExecuteAsync(Cancellation).WaitAsync(CheckLimit, Cancellation);
        var exchanges = host.Api.Exchanges.Skip(before).ToList();

        Assert.True(result.IsSuccess, $"Expected the list, got {result.Error?.Definition.Code}.");
        Assert.Equal(expected, result.Value.Select(type => type.Id).Order(StringComparer.Ordinal));
        foreach (var type in result.Value)
        {
            var category = categories.Single(category => category.GetProperty("patron_category_id").GetString() == type.Id);
            var fee = category.TryGetProperty("enrolment_fee", out var kohaFee) && kohaFee.ValueKind == JsonValueKind.Number
                ? kohaFee.GetDecimal()
                : 0m;
            Assert.Equal(fee, type.EnrolmentFee);
        }

        // Since brief 004 the list also reads the circulation rules, after the categories.
        Assert.Equal(2, exchanges.Count);
        var list = exchanges[0];
        Assert.EndsWith("/circulation_rules", exchanges[1].Uri.AbsolutePath, StringComparison.Ordinal);
        Assert.EndsWith("/patron_categories", list.Uri.AbsolutePath, StringComparison.Ordinal);
        Assert.Equal("?_per_page=-1", list.Uri.Query);
        Assert.Null(list.Body);

        var staff = categories.FirstOrDefault(category => category.GetProperty("category_type").GetString() == "S");
        Assert.True(staff.ValueKind == JsonValueKind.Object, "koha-config.md, section 2: the test Koha holds no category of the type Staff.");
        var refused = await AddAsync(
            host,
            patrons,
            RequiredRequest(staff.GetProperty("patron_category_id").GetString()!, "ANY", TestKohaPatrons.Unique()));
        Assert.Equal("patrons.invalid_patron_type", refused.Error?.Definition.Code);
        Assert.DoesNotContain(host.Api.Exchanges, exchange => exchange.Method == HttpMethod.Post);
    }

    [Fact]
    public async Task Behavior_003_14_lists_the_values_of_bsort1()
    {
        using var host = new TestKohaHost(Settings());
        using var client = host.CreateApiClient();
        var values = await ListRawAsync(client, "authorised_value_categories/Bsort1/authorised_values?_per_page=-1");
        Assert.True(values.Count > 0, "koha-config.md, section 2: the test Koha holds no value in the authorised value category Bsort1.");

        var before = host.Api.Exchanges.Count;
        var result = await host.Resolve<IListPatronGroupsUseCase>().ExecuteAsync(Cancellation).WaitAsync(CheckLimit, Cancellation);
        var exchanges = host.Api.Exchanges.Skip(before).ToList();

        Assert.True(result.IsSuccess, $"Expected the list, got {result.Error?.Definition.Code}.");
        Assert.Equal(
            values.Select(value => value.GetProperty("value").GetString()).Order(StringComparer.Ordinal),
            result.Value.Select(group => group.Id).Order(StringComparer.Ordinal));
        foreach (var group in result.Value)
        {
            var description = values.Single(value => value.GetProperty("value").GetString() == group.Id)
                .GetProperty("description").GetString();
            Assert.Equal(string.IsNullOrEmpty(description) ? group.Id : description, group.Name);
        }

        var list = Assert.Single(exchanges);
        Assert.EndsWith("/authorised_value_categories/Bsort1/authorised_values", list.Uri.AbsolutePath, StringComparison.Ordinal);
        Assert.Equal("?_per_page=-1", list.Uri.Query);
        Assert.Null(list.Body);
    }

    [Fact]
    public async Task Behavior_003_21_reads_a_patron_added_with_every_field_as_it_was_sent()
    {
        using var host = new TestKohaHost(Settings());
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var freeType = await FreeTypeAsync(client);
        var group = await GroupAsync(client);
        var unique = TestKohaPatrons.Unique();
        var added = await AddAsync(host, patrons, FullRequest(freeType, group, unique));
        Assert.True(added.IsSuccess, $"Expected the patron, got {added.Error?.Definition.Code}.");

        var result = await host.Resolve<IGetPatronUseCase>()
            .ExecuteAsync(new GetPatronRequest(added.Value.Id), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

        Assert.True(result.IsSuccess, $"Expected the patron, got {result.Error?.Definition.Code}.");
        Assert.Equal(
            new GetPatronResponse(
                added.Value.Id,
                added.Value.CardNumber,
                "Mei Ling",
                $"MOCHECK{unique}",
                "陈美玲",
                "2026-12-04",
                "2027-12-04",
                freeType,
                group,
                PatronGender.Female,
                NormalizedIc(unique),
                "012-345 6789",
                "meiling@example.com",
                "12 Jalan Example",
                "Taman Example",
                "Kuala Lumpur",
                "Wilayah Persekutuan",
                "50000",
                "Malaysia",
                "Prefers a phone call.",
                Expired: false),
            result.Value);
        var read = Assert.Single(host.Api.Exchanges, exchange => exchange.Method == HttpMethod.Get && exchange.Uri.AbsolutePath.EndsWith($"/patrons/{added.Value.Id}", StringComparison.Ordinal));
        Assert.Equal("extended_attributes", read.KohaHeaders["x-koha-embed"]);
    }

    /// <summary>
    /// Brief 017, rule 1: Koha's <c>getPatron</c> reports <c>expired</c> as a JSON boolean, <c>true</c> for an expiry
    /// date in the past and <c>false</c> for one in the future, and Minioasis returns exactly that value.
    /// </summary>
    [Fact]
    public async Task Rule_017_1_returns_kohas_own_expired_value_for_an_expired_and_a_current_patron()
    {
        using var host = new TestKohaHost(Settings());
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var freeType = await FreeTypeAsync(client);
        var unique = TestKohaPatrons.Unique();
        var expired = await CreatePatronAsync(client, patrons, $"CHECK017 Expired {unique}", freeType, "2020-01-01");
        var current = await CreatePatronAsync(client, patrons, $"CHECK017 Current {unique}", freeType, "2099-12-31");

        foreach (var (patronId, expiryDate, expected) in new[] { (expired, "2020-01-01", true), (current, "2099-12-31", false) })
        {
            var koha = await patrons.GetAsync(patronId);
            Assert.Equal(expiryDate, koha.GetProperty("expiry_date").GetString());
            Assert.Equal(expected ? JsonValueKind.True : JsonValueKind.False, koha.GetProperty("expired").ValueKind);

            var record = await ReadAsync(host, patronId.ToString(CultureInfo.InvariantCulture));
            Assert.Equal(expiryDate, record.ExpiryDate);
            Assert.Equal(expected, record.Expired);
        }
    }

    [Fact]
    public async Task Behavior_003_23_reports_a_patron_number_that_koha_does_not_have_as_not_found()
    {
        using var host = new TestKohaHost(Settings());

        var result = await host.Resolve<IGetPatronUseCase>()
            .ExecuteAsync(new GetPatronRequest(AbsentPatronNumber.ToString(CultureInfo.InvariantCulture)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

        Assert.Equal("patrons.not_found", result.Error?.Definition.Code);
    }

    [Fact]
    public async Task Behavior_003_25_records_the_enrolment_fee_once_and_koha_then_holds_the_balance_0()
    {
        using var host = new TestKohaHost(Settings());
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var paid = await PaidTypeAsync(client);
        var group = await GroupAsync(client);
        var unique = TestKohaPatrons.Unique();

        var result = await AddAsync(host, patrons, RequiredRequest(paid.Code, group, unique));

        Assert.True(result.IsSuccess, $"Expected the patron, got {result.Error?.Definition.Code}.");
        Assert.Equal(paid.Fee, result.Value.EnrolmentFee);
        Assert.Equal(EnrolmentFeePayment.Recorded, result.Value.EnrolmentFeePayment);
        var posts = host.Api.Exchanges.Where(exchange => exchange.Method == HttpMethod.Post).ToList();
        Assert.Equal(2, posts.Count);
        Assert.EndsWith("/patrons", posts[0].Uri.AbsolutePath, StringComparison.Ordinal);
        Assert.EndsWith($"/patrons/{result.Value.Id}/account/credits", posts[1].Uri.AbsolutePath, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Created, posts[1].Status);
        var payment = JsonDocument.Parse(posts[1].Body!).RootElement;
        Assert.Equal(
            ["amount", "credit_type", "library_id"],
            payment.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.Equal(paid.Fee, payment.GetProperty("amount").GetDecimal());
        Assert.Equal("PAYMENT", payment.GetProperty("credit_type").GetString());
        Assert.Equal(TestKohaHost.LibraryId, payment.GetProperty("library_id").GetString());
        Assert.Equal(0m, await patrons.BalanceAsync(int.Parse(result.Value.Id, CultureInfo.InvariantCulture)));
    }

    /// <summary>
    /// The edit keeps the patron type <c>FREE</c> and the group, so that no enrolment fee can be charged
    /// (<c>koha-config.md</c>, section 6), and changes every other field; each optional field is emptied.
    /// </summary>
    [Fact]
    public async Task Rule_009_5_an_edit_changes_every_field_clears_the_optional_ones_and_keeps_the_card_number()
    {
        using var host = new TestKohaHost(Settings());
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var freeType = await FreeTypeAsync(client);
        var group = await GroupAsync(client);
        var unique = TestKohaPatrons.Unique();
        var added = await AddAsync(host, patrons, FullRequest(freeType, group, unique));
        Assert.True(added.IsSuccess, $"Expected the patron, got {added.Error?.Definition.Code}.");
        var edited = EditedRequest(freeType, group, unique);

        var result = await UpdateAsync(host, added.Value.Id, edited);

        Assert.True(result.IsSuccess, $"Expected the change, got {result.Error?.Definition.Code}.");
        Assert.Equal(
            new GetPatronResponse(
                added.Value.Id,
                added.Value.CardNumber,
                "Zhi Hao",
                $"MOEDIT{unique}",
                null,
                "2026-12-05",
                "2028-01-31",
                freeType,
                group,
                PatronGender.Male,
                $"MOE{unique}",
                "013-999 0000",
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                Expired: false),
            await ReadAsync(host, added.Value.Id));
        var patron = await patrons.GetAsync(int.Parse(added.Value.Id, CultureInfo.InvariantCulture));
        Assert.Equal("Zhi Hao", patron.GetProperty("preferred_name").GetString());
        Assert.Equal(TestKohaHost.LibraryId, patron.GetProperty("library_id").GetString());
        Assert.Matches(UseridPattern(), patron.GetProperty("userid").GetString()!);
        var change = Assert.Single(host.Api.Exchanges, exchange => exchange.Method == HttpMethod.Put);
        Assert.Equal(HttpStatusCode.OK, change.Status);
    }

    [Fact]
    public async Task Rule_009_7_giving_a_patron_another_patrons_ic_is_refused_and_the_record_is_unchanged()
    {
        using var host = new TestKohaHost(Settings());
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var freeType = await FreeTypeAsync(client);
        var group = await GroupAsync(client);
        var first = TestKohaPatrons.Unique();
        var second = first + "B";
        var firstPatron = await AddAsync(host, patrons, FullRequest(freeType, group, first));
        var secondPatron = await AddAsync(host, patrons, FullRequest(freeType, group, second));
        Assert.True(firstPatron.IsSuccess, $"Expected the first patron, got {firstPatron.Error?.Definition.Code}.");
        Assert.True(secondPatron.IsSuccess, $"Expected the second patron, got {secondPatron.Error?.Definition.Code}.");
        var before = await ReadAsync(host, firstPatron.Value.Id);
        var preferredName = (await patrons.GetAsync(int.Parse(firstPatron.Value.Id, CultureInfo.InvariantCulture)))
            .GetProperty("preferred_name").GetString();

        var result = await UpdateAsync(
            host,
            firstPatron.Value.Id,
            EditedRequest(freeType, group, first) with
            {
                Ic = SubmittedField.Of(NormalizedIc(second))
            });

        Assert.False(result.IsSuccess, "Koha accepted a second patron with the same IC.");
        Assert.Equal("patrons.ic_already_registered", result.Error.Definition.Code);
        Assert.Equal(before, await ReadAsync(host, firstPatron.Value.Id));
        Assert.Equal(
            preferredName,
            (await patrons.GetAsync(int.Parse(firstPatron.Value.Id, CultureInfo.InvariantCulture))).GetProperty("preferred_name").GetString());
    }

    [Fact]
    public async Task Rule_009_4_editing_a_patron_number_that_koha_does_not_have_or_a_staff_patron_is_not_found()
    {
        using var host = new TestKohaHost(Settings());
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var freeType = await FreeTypeAsync(client);
        var group = await GroupAsync(client);
        var unique = TestKohaPatrons.Unique();
        var staffPatron = await CreateStaffPatronAsync(client, patrons, unique);

        var absent = await UpdateAsync(host, AbsentPatronNumber.ToString(CultureInfo.InvariantCulture), EditedRequest(freeType, group, unique));
        var staff = await UpdateAsync(host, staffPatron.ToString(CultureInfo.InvariantCulture), EditedRequest(freeType, group, unique));

        Assert.Equal("patrons.not_found", absent.Error?.Definition.Code);
        Assert.Equal("patrons.not_found", staff.Error?.Definition.Code);
        Assert.DoesNotContain(host.Api.Exchanges, exchange => exchange.Method == HttpMethod.Put);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private TestKohaSettings Settings()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        return settings!;
    }

    /// <summary>
    /// A patron type with the fee 0, from Koha's own list (<c>koha-config.md</c>, section 2). The check fails with a
    /// message that names what is missing when the test Koha holds none.
    /// </summary>
    private static async Task<string> FreeTypeAsync(HttpClient client)
    {
        var free = (await PatronTypesAsync(client)).FirstOrDefault(type => type.Fee == 0m);
        Assert.True(
            free.Code is not null,
            "koha-config.md, section 2: the test Koha holds no patron type (a patron category that is not of the type Staff) with the enrolment fee 0.");
        return free.Code;
    }

    /// <summary>A patron type with a fee of more than 0, from Koha's own list (<c>koha-config.md</c>, section 2).</summary>
    private static async Task<(string Code, decimal Fee)> PaidTypeAsync(HttpClient client)
    {
        var paid = (await PatronTypesAsync(client)).FirstOrDefault(type => type.Fee > 0m);
        Assert.True(
            paid.Code is not null,
            "koha-config.md, section 2: the test Koha holds no patron type with an enrolment fee of more than 0.");
        return paid;
    }

    /// <summary>A group, from Koha's own list of the values of <c>Bsort1</c> (<c>koha-config.md</c>, section 2).</summary>
    private static async Task<string> GroupAsync(HttpClient client)
    {
        var groups = await ListRawAsync(client, "authorised_value_categories/Bsort1/authorised_values?_per_page=-1");
        Assert.True(groups.Count > 0, "koha-config.md, section 2: the test Koha holds no value in the authorised value category Bsort1.");
        return groups[0].GetProperty("value").GetString()!;
    }

    private static async Task<IReadOnlyList<(string Code, decimal Fee)>> PatronTypesAsync(HttpClient client) =>
        [
            .. (await ListRawAsync(client, "patron_categories?_per_page=-1"))
                .Where(category => category.GetProperty("category_type").GetString() != "S")
                .Select(category => (
                    Code: category.GetProperty("patron_category_id").GetString()!,
                    Fee: category.TryGetProperty("enrolment_fee", out var fee) && fee.ValueKind == JsonValueKind.Number ? fee.GetDecimal() : 0m)),
        ];

    private static async Task<IReadOnlyList<JsonElement>> ListRawAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path, Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        return [.. list.EnumerateArray()];
    }

    /// <summary>Adds the patron, and records any patron that Koha created so that the check removes it.</summary>
    private static async Task<ApplicationResult<AddPatronResponse>> AddAsync(
        TestKohaHost host,
        TestKohaPatrons patrons,
        AddPatronRequest request)
    {
        var result = await host.Resolve<IAddPatronUseCase>().ExecuteAsync(request, Cancellation).WaitAsync(CheckLimit, Cancellation);
        if (result.IsSuccess)
        {
            patrons.Created(int.Parse(result.Value.Id, CultureInfo.InvariantCulture));
        }
        else
        {
            // Koha can have created the patron although the add failed, for example with a 201 that has no card
            // number. Every last name of these checks is unique, so the patron is found by it.
            foreach (var patronId in await patrons.FindBySurnameAsync(request.LastName.Text!.Trim()))
            {
                patrons.Created(patronId);
            }
        }

        return result;
    }

    /// <summary>The patron's record as Minioasis reads it (brief 003).</summary>
    private static async Task<GetPatronResponse> ReadAsync(TestKohaHost host, string id)
    {
        var read = await host.Resolve<IGetPatronUseCase>()
            .ExecuteAsync(new GetPatronRequest(id), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(read.IsSuccess, $"Expected the patron, got {read.Error?.Definition.Code}.");
        return read.Value;
    }

    private static async Task<ApplicationResult<UpdatePatronResponse>> UpdateAsync(
        TestKohaHost host,
        string id,
        AddPatronRequest fields) =>
        await host.Resolve<IUpdatePatronUseCase>()
            .ExecuteAsync(new UpdatePatronRequest(id, fields), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    /// <summary>
    /// The edit of rule 5: every field other than the patron type and the group changed, and no optional field. The
    /// IC is <c>MOE</c> followed by <paramref name="unique"/>.
    /// </summary>
    private static AddPatronRequest EditedRequest(string patronType, string group, string unique) => new()
    {
        FirstName = SubmittedField.Of("Zhi Hao"),
        LastName = SubmittedField.Of($"MOEDIT{unique}"),
        DateEnrolled = SubmittedField.Of("2026-12-05"),
        ExpiryDate = SubmittedField.Of("2028-01-31"),
        PatronTypeId = SubmittedField.Of(patronType),
        GroupId = SubmittedField.Of(group),
        Gender = SubmittedField.Of("male"),
        Ic = SubmittedField.Of($"moe-{unique.ToLowerInvariant()}"),
        Mobile = SubmittedField.Of("013-999 0000"),
    };

    /// <summary>
    /// Creates a patron in a category of the type "Staff" with <c>addPatron</c>, and records it for the clean-up. The
    /// check uses it in place of the service account, so that a fault in rule 4 cannot change the service account.
    /// </summary>
    private static async Task<int> CreateStaffPatronAsync(HttpClient client, TestKohaPatrons patrons, string unique)
    {
        var categories = await ListRawAsync(client, "patron_categories?_per_page=-1");
        var staff = categories.FirstOrDefault(category => category.GetProperty("category_type").GetString() == "S");
        Assert.True(staff.ValueKind == JsonValueKind.Object, "koha-config.md, section 2: the test Koha holds no category of the type Staff.");
        var body = new
        {
            firstname = "Mei Ling",
            surname = $"MOSTAFF{unique}",
            category_id = staff.GetProperty("patron_category_id").GetString(),
            library_id = TestKohaHost.LibraryId,
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, "patrons") { Content = JsonContent.Create(body) };
        request.Headers.Add("x-confirm-not-duplicate", "1");
        using var response = await client.SendAsync(request, Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var patronId = (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("patron_id").GetInt32();
        patrons.Created(patronId);
        return patronId;
    }

    /// <summary>
    /// Creates a patron of the patron type <paramref name="patronType"/> with <c>addPatron</c>, and records it for the
    /// clean-up. The check calls Koha directly, so that the patron needs no group and no IC.
    /// </summary>
    private static async Task<int> CreatePatronAsync(
        HttpClient client,
        TestKohaPatrons patrons,
        string lastName,
        string patronType,
        string expiryDate)
    {
        var body = new
        {
            firstname = "Mei Ling",
            surname = lastName,
            category_id = patronType,
            library_id = TestKohaHost.LibraryId,
            date_enrolled = "2019-01-01",
            expiry_date = expiryDate,
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, "patrons") { Content = JsonContent.Create(body) };
        request.Headers.Add("x-confirm-not-duplicate", "1");
        using var response = await client.SendAsync(request, Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var patronId = (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("patron_id").GetInt32();
        patrons.Created(patronId);
        return patronId;
    }

    /// <summary>The IC of <see cref="FullRequest"/> as Minioasis normalizes it.</summary>
    private static string NormalizedIc(string unique) => $"MO{unique}";

    private static AddPatronRequest FullRequest(string patronType, string group, string unique) =>
        RequiredRequest(patronType, group, unique) with
        {
            LastName = SubmittedField.Of($"MOCHECK{unique}"),
            ChineseName = SubmittedField.Of("陈美玲"),
            Ic = SubmittedField.Of($"mo-{unique.ToLowerInvariant()}"),
            Email = SubmittedField.Of("meiling@example.com"),
            AddressLine1 = SubmittedField.Of("12 Jalan Example"),
            AddressLine2 = SubmittedField.Of("Taman Example"),
            City = SubmittedField.Of("Kuala Lumpur"),
            State = SubmittedField.Of("Wilayah Persekutuan"),
            Postcode = SubmittedField.Of("50000"),
            Country = SubmittedField.Of("Malaysia"),
            Note = SubmittedField.Of("Prefers a phone call."),
        };

    private static AddPatronRequest RequiredRequest(string patronType, string group, string unique) => new()
    {
        FirstName = SubmittedField.Of("Mei Ling"),
        LastName = SubmittedField.Of($"MOCHECK{unique}"),
        DateEnrolled = SubmittedField.Of("2026-12-04"),
        ExpiryDate = SubmittedField.Of("2027-12-04"),
        PatronTypeId = SubmittedField.Of(patronType),
        GroupId = SubmittedField.Of(group),
        Gender = SubmittedField.Of("female"),
        Ic = SubmittedField.Of($"MO{unique}"),
        Mobile = SubmittedField.Of("012-345 6789"),
    };

    [GeneratedRegex("^mo-[0-9a-f]{32}$")]
    private static partial Regex UseridPattern();

}
