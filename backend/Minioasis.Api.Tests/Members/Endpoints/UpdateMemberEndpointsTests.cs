using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Minioasis.Api.Tests.Members.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Results;
using Minioasis.Application.Members.UseCases;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Api.Tests.Members.Endpoints;

/// <summary>
/// <c>PUT /api/v1/members/{id}</c> (brief 009, part 3), with only the Koha gateways replaced.
/// </summary>
public sealed class UpdateMemberEndpointsTests
{
    private const string MembersRoute = "/api/v1/members";

    private static JsonObject ValidBody() => new()
    {
        ["firstName"] = "Mei Ling",
        ["lastName"] = "Tan",
        ["dateEnrolled"] = "2026-12-04",
        ["expiryDate"] = "2027-12-04",
        ["memberTypeId"] = "M3",
        ["groupId"] = "FAMILY",
        ["gender"] = "female",
        ["ic"] = "900101-01-1234",
        ["mobile"] = "012-345 6789",
        ["email"] = "  ",
        ["note"] = null,
    };

    [Fact]
    public async Task Rule_009_5_returns_204_without_a_body_and_the_route_value_and_the_body_reach_the_gateway()
    {
        var koha = new FakeMemberGateways { Stored = StoredMemberGatewayResult.Found(new StoredMember("M3", "BRANCH2")) };
        await using var factory = HostWith(koha);

        using var response = await PutAsync(factory, "42", ValidBody());

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        var (id, member, libraryCode) = koha.LastUpdate!.Value;
        Assert.Equal(42, id.Value);
        Assert.Equal(42, koha.LastMemberId!.Value);
        Assert.Equal("BRANCH2", libraryCode);
        Assert.Equal("Mei Ling", member.FirstName);
        Assert.Equal("900101011234", member.Ic);
        Assert.Null(member.Email);
        Assert.Null(member.Note);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("01")]
    [InlineData("abc")]
    [InlineData("2147483648")]
    public async Task Rule_009_1_returns_400_for_an_invalid_identifier_without_calling_koha(string id)
    {
        var koha = new FakeMemberGateways();
        await using var factory = HostWith(koha);

        using var response = await PutAsync(factory, id, ValidBody());

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "members.invalid_identifier",
            "Invalid member identifier",
            "The member identifier must be a valid positive identifier.");
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task An_empty_identifier_matches_the_route_of_add_member_and_returns_405()
    {
        await using var factory = HostWith(new FakeMemberGateways());
        var content = new StringContent(ValidBody().ToJsonString(), Encoding.UTF8, "application/json");

        using var response = await factory.CreateStaffClient().PutAsync(MembersRoute, content, TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.MethodNotAllowed,
            "method_not_allowed",
            "Method not allowed",
            "This resource does not support the request method.");
        Assert.Equal(["POST"], response.Content.Headers.Allow);
    }

    [Fact]
    public async Task Rule_009_2_returns_400_invalid_request_for_a_body_that_is_not_json_without_calling_koha()
    {
        var koha = new FakeMemberGateways();
        await using var factory = HostWith(koha);
        var content = new StringContent(ValidBody().ToJsonString(), Encoding.UTF8, "text/plain");

        using var response = await factory.CreateStaffClient().PutAsync($"{MembersRoute}/42", content, TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "members.invalid_request",
            "Invalid request",
            "The request must be a JSON object.");
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Rule_009_2_returns_400_for_a_missing_required_field_without_calling_koha()
    {
        var koha = new FakeMemberGateways();
        await using var factory = HostWith(koha);
        var body = ValidBody();
        body.Remove("ic");

        using var response = await PutAsync(factory, "42", body);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "members.invalid_ic",
            "Invalid IC",
            "The IC must have from 1 to 32 letters and digits.");
        Assert.Equal(0, koha.Calls);
    }

    [Theory]
    [InlineData("memberTypeId", "NOPE", "members.invalid_member_type", "Invalid member type", "Choose a member type from the list.")]
    [InlineData("memberTypeId", "STAFF", "members.invalid_member_type", "Invalid member type", "Choose a member type from the list.")]
    [InlineData("groupId", "NOPE", "members.invalid_group", "Invalid group", "Choose a group from the list.")]
    public async Task Rule_009_3_returns_400_for_a_member_type_or_group_that_koha_does_not_list(
        string field,
        string value,
        string code,
        string title,
        string detail)
    {
        var koha = new FakeMemberGateways();
        await using var factory = HostWith(koha);
        var body = ValidBody();
        body[field] = value;

        using var response = await PutAsync(factory, "42", body);

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, code, title, detail);
        Assert.Null(koha.LastMemberId);
        Assert.Null(koha.LastUpdate);
    }

    public static TheoryData<string, StoredMemberGatewayResult, UpdateMemberOutcome> NotFoundCases => new()
    {
        { "no such patron", StoredMemberGatewayResult.Failed(GetMemberOutcome.NotFound), UpdateMemberOutcome.Updated },
        { "staff patron", StoredMemberGatewayResult.Found(new StoredMember("STAFF", "MAIN")), UpdateMemberOutcome.Updated },
        { "deleted before the change", StoredMemberGatewayResult.Found(new StoredMember("M3", "MAIN")), UpdateMemberOutcome.NotFound },
    };

    [Theory]
    [MemberData(nameof(NotFoundCases))]
    public async Task Rule_009_4_returns_404_with_the_number_in_the_detail(
        string name,
        StoredMemberGatewayResult stored,
        UpdateMemberOutcome updated)
    {
        var koha = new FakeMemberGateways { Stored = stored, Updated = updated };
        await using var factory = HostWith(koha);

        using var response = await PutAsync(factory, "42", ValidBody());

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.NotFound,
            "members.not_found",
            "Member not found",
            "No member was found with identifier 42.");
        Assert.True(name == "deleted before the change" || koha.LastUpdate is null, $"{name}: the change was sent.");
    }

    [Fact]
    public async Task Rule_009_7_returns_409_when_the_ic_is_already_registered()
    {
        await using var factory = HostWith(new FakeMemberGateways { Updated = UpdateMemberOutcome.IcAlreadyRegistered });

        using var response = await PutAsync(factory, "42", ValidBody());

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.Conflict,
            "members.ic_already_registered",
            "IC already registered",
            "Another member already has this IC.");
        Assert.DoesNotContain(factory.Logs.Entries, entry => entry.Level >= LogLevel.Error);
    }

    [Theory]
    [InlineData(UpdateMemberOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(UpdateMemberOutcome.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData(UpdateMemberOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Rule_009_7_masks_each_koha_failure_of_the_change_and_logs_the_operation(
        UpdateMemberOutcome outcome,
        HttpStatusCode status)
    {
        await using var factory = HostWith(new FakeMemberGateways { Updated = outcome });

        using var response = await PutAsync(factory, "42", ValidBody());

        await ProblemAssert.IsMaskedAsync(response, status);
        Assert.Contains(factory.Logs.Entries, entry => entry.Level == LogLevel.Error && entry.Message.Contains("members.update", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(GetMemberOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(GetMemberOutcome.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData(GetMemberOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Masks_each_koha_failure_of_the_read_and_sends_no_change(GetMemberOutcome outcome, HttpStatusCode status)
    {
        var koha = new FakeMemberGateways { Stored = StoredMemberGatewayResult.Failed(outcome) };
        await using var factory = HostWith(koha);

        using var response = await PutAsync(factory, "42", ValidBody());

        await ProblemAssert.IsMaskedAsync(response, status);
        Assert.Null(koha.LastUpdate);
        Assert.Contains(factory.Logs.Entries, entry => entry.Level == LogLevel.Error && entry.Message.Contains("members.update", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(ListOutcome.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData(ListOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Masks_a_failure_of_either_list_and_sends_no_change(ListOutcome outcome, HttpStatusCode status)
    {
        var categoriesFail = new FakeMemberGateways { Categories = ListGatewayResult<PatronCategory>.Failed(outcome) };
        var groupsFail = new FakeMemberGateways { Groups = ListGatewayResult<GroupValue>.Failed(outcome) };

        foreach (var koha in new[] { categoriesFail, groupsFail })
        {
            await using var factory = HostWith(koha);

            using var response = await PutAsync(factory, "42", ValidBody());

            await ProblemAssert.IsMaskedAsync(response, status);
            Assert.Null(koha.LastUpdate);
        }
    }

    [Fact]
    public async Task The_unmodified_host_resolves_the_koha_gateway_and_the_use_case()
    {
        await using var factory = new ApiTestHostFactory();
        _ = factory.Server;
        using var scope = factory.Services.CreateScope();

        Assert.Equal("KohaUpdateMemberAdapter", scope.ServiceProvider.GetRequiredService<IUpdateMemberGateway>().GetType().Name);
        Assert.Equal("UpdateMemberUseCase", scope.ServiceProvider.GetRequiredService<IUpdateMemberUseCase>().GetType().Name);
    }

    /// <summary>
    /// Every value that the test searches the log for is one that a log line cannot hold by chance: each text holds the
    /// marker <c>Zqx18</c>, and each date is far from the day the test runs.
    /// </summary>
    [Fact]
    public async Task Logs_no_value_of_a_request_field_on_success_and_failure_paths()
    {
        var groups = ListGatewayResult<GroupValue>.Listed([new GroupValue("Zqx18Group", "Zqx18GroupName")]);
        var hosts = new[]
        {
            new FakeMemberGateways { Groups = groups },
            new FakeMemberGateways { Groups = groups, Updated = UpdateMemberOutcome.IcAlreadyRegistered },
            new FakeMemberGateways { Groups = groups, Updated = UpdateMemberOutcome.InvalidResponse },
            new FakeMemberGateways { Groups = groups, Stored = StoredMemberGatewayResult.Failed(GetMemberOutcome.NotFound) },
        };
        var text = new StringBuilder();
        var statuses = new List<HttpStatusCode>();

        foreach (var koha in hosts)
        {
            await using var factory = HostWith(koha);
            using (var response = await PutAsync(factory, "42", DistinctiveBody()))
            {
                statuses.Add(response.StatusCode);
            }

            var invalid = DistinctiveBody();
            invalid["email"] = "Zqx18 bad@email";
            using (var response = await PutAsync(factory, "42", invalid))
            {
                statuses.Add(response.StatusCode);
            }

            text.AppendJoin('\n', factory.Logs.Entries.Select(entry => string.Join('\n', [entry.Message, .. entry.Values.Select(pair => $"{pair.Key}={pair.Value}"), entry.Exception?.ToString()])));
        }

        Assert.Equal(
            [
                HttpStatusCode.NoContent, HttpStatusCode.BadRequest,
                HttpStatusCode.Conflict, HttpStatusCode.BadRequest,
                HttpStatusCode.BadGateway, HttpStatusCode.BadRequest,
                HttpStatusCode.NotFound, HttpStatusCode.BadRequest,
            ],
            statuses);
        string[] values = ["Zqx18", "陈美玲", "1987-03-29", "2093-11-17", "zqx18-ic-907315", "ZQX18IC907315", "zqx18.email@zqx18.example"];
        var logged = text.ToString();
        Assert.All(values, value => Assert.DoesNotContain(value, logged, StringComparison.Ordinal));
    }

    private static JsonObject DistinctiveBody() => new()
    {
        ["firstName"] = "Zqx18FirstName",
        ["lastName"] = "Zqx18LastName",
        ["chineseName"] = "Zqx18陈美玲",
        ["dateEnrolled"] = "1987-03-29",
        ["expiryDate"] = "2093-11-17",
        ["memberTypeId"] = "M3",
        ["groupId"] = "Zqx18Group",
        ["gender"] = "female",
        ["ic"] = "zqx18-ic-907315",
        ["mobile"] = "Zqx18 Mobile 6127",
        ["email"] = "zqx18.email@zqx18.example",
        ["addressLine1"] = "Zqx18 Address One",
        ["addressLine2"] = "Zqx18 Address Two",
        ["city"] = "Zqx18City",
        ["state"] = "Zqx18State",
        ["postcode"] = "Zqx18Postcode",
        ["country"] = "Zqx18Country",
        ["note"] = "Zqx18 Note",
    };

    private static ApiTestHostFactory HostWith(FakeMemberGateways koha) =>
        new(services =>
        {
            services.RemoveAll<IListPatronCategoriesGateway>();
            services.RemoveAll<IListMemberGroupsGateway>();
            services.RemoveAll<IUpdateMemberGateway>();
            services.AddSingleton<IListPatronCategoriesGateway>(koha);
            services.AddSingleton<IListMemberGroupsGateway>(koha);
            services.AddSingleton<IUpdateMemberGateway>(koha);
        });

    private static Task<HttpResponseMessage> PutAsync(ApiTestHostFactory factory, string id, JsonObject body)
    {
        var content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        return factory.CreateStaffClient().PutAsync($"{MembersRoute}/{id}", content, TestContext.Current.CancellationToken);
    }
}
