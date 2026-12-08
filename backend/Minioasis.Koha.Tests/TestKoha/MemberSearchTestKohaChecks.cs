using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Requests;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Members.UseCases;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The check of brief 006 against the test Koha (TS-013): rules 2 to 5 with one member found by each of the four
/// ways, a member without an IC found by name, and no patron of a category of the type "Staff" returned, the service
/// account included. It runs the use case of Application with the Koha integration, as Api does. It creates three
/// patrons with a unique last name and deletes them. It needs a member type and a category of the type "Staff" in the
/// test Koha (<c>koha-config.md</c>, section 2, and the service account's own category). It skips itself when the five
/// MINIOASIS_TEST_KOHA_* variables are absent.
/// </summary>
[Trait("Category", "TestKoha")]
public sealed class MemberSearchTestKohaChecks
{
    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    [Fact]
    public async Task Rules_006_2_to_5_find_each_member_by_each_way_and_never_a_staff_patron()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var categories = await ListAsync(client, "patron_categories?_per_page=-1");
        var memberType = categories.FirstOrDefault(category => category.GetProperty("category_type").GetString() != "S");
        var staffType = categories.FirstOrDefault(category => category.GetProperty("category_type").GetString() == "S");
        Assert.True(memberType.ValueKind == JsonValueKind.Object, "The test Koha holds no member type.");
        Assert.True(staffType.ValueKind == JsonValueKind.Object, "The test Koha holds no patron category of the type Staff.");
        var memberTypeCode = memberType.GetProperty("patron_category_id").GetString()!;
        var staffTypeCode = staffType.GetProperty("patron_category_id").GetString()!;

        var unique = TestKohaPatrons.Unique();
        var lastName = $"MOFIND{unique}";
        var digits = DateTime.UtcNow.ToString("HHmmssfff", CultureInfo.InvariantCulture);
        var zhiHao = await CreateAsync(client, patrons, new
        {
            firstname = "Zhi Hao",
            surname = lastName,
            other_name = $"王志豪{unique}",
            phone = $"+60 12-{digits}",
            category_id = memberTypeCode,
            expiry_date = "2099-12-31",
            extended_attributes = new[] { new { type = "IC", value = $"MO{unique}" } },
        });
        var meiLing = await CreateAsync(client, patrons, new
        {
            firstname = "Mei Ling",
            surname = lastName,
            category_id = memberTypeCode,
            expiry_date = "2020-01-01",
        });
        var staff = await CreateAsync(client, patrons, new
        {
            firstname = "Zhi Hao",
            surname = lastName,
            phone = $"+60 12-{digits}",
            category_id = staffTypeCode,
            expiry_date = "2099-12-31",
        });
        var zhiHaoCard = (await patrons.GetAsync(zhiHao)).GetProperty("cardnumber").GetString()!;
        Assert.True(zhiHaoCard.All(char.IsAsciiDigit), "The test Koha gave a card number that is not digits; autoMemberNum is expected on.");

        // Rule 2.1: the card number with a leading zero.
        Assert.Equal([zhiHao.ToString(CultureInfo.InvariantCulture)], Ids(await SearchAsync(host, "0" + zhiHaoCard)));

        // Rule 2.2: the IC in other letter case, and typed with a hyphen and a space in it.
        Assert.Equal([zhiHao.ToString(CultureInfo.InvariantCulture)], Ids(await SearchAsync(host, $"mo{unique.ToLowerInvariant()}")));
        Assert.Equal([zhiHao.ToString(CultureInfo.InvariantCulture)], Ids(await SearchAsync(host, $"mo-{unique[..6]} {unique[6..].ToLowerInvariant()}")));

        // Rule 2.3: the last digits of the mobile number; the staff patron with the same number is left out (rule 3).
        Assert.Equal([zhiHao.ToString(CultureInfo.InvariantCulture)], Ids(await SearchAsync(host, digits[3..])));

        // Rule 2.4: words in different names, in other letter case, the Chinese name included; a member without an IC.
        Assert.Equal([meiLing.ToString(CultureInfo.InvariantCulture)], Ids(await SearchAsync(host, $"mei {lastName.ToLowerInvariant()}")));
        Assert.Equal([zhiHao.ToString(CultureInfo.InvariantCulture)], Ids(await SearchAsync(host, $"志豪{unique} zhi")));

        // A % in the text matches only itself.
        Assert.Empty(Ids(await SearchAsync(host, $"MO%FIND{unique}")));

        // Rules 3 to 5: by the last name, both members and not the staff patron, ordered by first name, with the
        // member type name and Koha's expired value; the total counts beyond the page.
        var both = await SearchAsync(host, lastName);
        Assert.Equal(2, both.Total);
        Assert.Equal([meiLing.ToString(CultureInfo.InvariantCulture), zhiHao.ToString(CultureInfo.InvariantCulture)], Ids(both));
        Assert.Equal([true, false], both.Members.Select(member => member.Expired));
        Assert.All(both.Members, member => Assert.Equal(NameOrCode(memberType), member.MemberTypeName));
        Assert.Equal(
            new MemberSummaryResponse(
                zhiHao.ToString(CultureInfo.InvariantCulture), zhiHaoCard, "Zhi Hao", lastName, $"王志豪{unique}", $"MO{unique}",
                $"+60 12-{digits}", NameOrCode(memberType), "2099-12-31", Expired: false),
            both.Members[1]);
        Assert.Null(both.Members[0].Ic);

        Assert.True(MemberSearch.TryCreate(lastName, out var search));
        var firstOnly = await host.Resolve<ISearchMembersGateway>()
            .SearchMembersAsync(search, [staffTypeCode], 1, TestContext.Current.CancellationToken)
            .WaitAsync(CheckLimit, TestContext.Current.CancellationToken);
        Assert.Equal(2, firstOnly.Total);
        Assert.Equal(meiLing.ToString(CultureInfo.InvariantCulture), Assert.Single(firstOnly.Members!).Id);

        // Rule 3: no patron of a category of the type Staff, the service account included, is found by its card
        // number or its last name.
        var staffCodes = categories.Where(category => category.GetProperty("category_type").GetString() == "S")
            .Select(category => category.GetProperty("patron_category_id").GetString()!);
        foreach (var code in staffCodes)
        {
            foreach (var patron in await ListAsync(client, $"patrons?category_id={Uri.EscapeDataString(code)}&_match=exact&_per_page=-1"))
            {
                var id = patron.GetProperty("patron_id").GetInt32().ToString(CultureInfo.InvariantCulture);
                foreach (var field in new[] { "cardnumber", "surname" })
                {
                    if (patron.TryGetProperty(field, out var value) && value.GetString() is { Length: > 0 } text)
                    {
                        Assert.DoesNotContain(id, Ids(await SearchAsync(host, text)));
                    }
                }
            }
        }

        Assert.DoesNotContain(staff.ToString(CultureInfo.InvariantCulture), Ids(both));
    }

    private static string NameOrCode(JsonElement category) =>
        category.TryGetProperty("name", out var name) && name.GetString() is { Length: > 0 } text
            ? text
            : category.GetProperty("patron_category_id").GetString()!;

    private static IReadOnlyList<string> Ids(MemberSearchResponse response) => [.. response.Members.Select(member => member.Id)];

    private static async Task<MemberSearchResponse> SearchAsync(TestKohaHost host, string text)
    {
        var result = await host.Resolve<ISearchMembersUseCase>()
            .ExecuteAsync(new SearchMembersRequest(text), TestContext.Current.CancellationToken)
            .WaitAsync(CheckLimit, TestContext.Current.CancellationToken);
        Assert.True(result.IsSuccess, $"Expected a result, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    /// <summary>Creates a patron in the test Koha's library with <c>addPatron</c>, and records it for the clean-up.</summary>
    private static async Task<int> CreateAsync(HttpClient client, TestKohaPatrons patrons, object fields)
    {
        var body = JsonSerializer.SerializeToNode(fields)!.AsObject();
        body["library_id"] = TestKohaHost.LibraryId;
        using var request = new HttpRequestMessage(HttpMethod.Post, "patrons") { Content = JsonContent.Create(body) };
        request.Headers.Add("x-confirm-not-duplicate", "1");
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var patronId = (await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("patron_id").GetInt32();
        patrons.Created(patronId);
        return patronId;
    }

    private static async Task<IReadOnlyList<JsonElement>> ListAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        return [.. list.EnumerateArray()];
    }
}
