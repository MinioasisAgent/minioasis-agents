using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Minioasis.Api.Tests.Members.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.UseCases;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Api.Tests.Members.Endpoints;

/// <summary>
/// The three routes of member types at the HTTP boundary (brief 004, part 3; behaviors 1, 3 to 10, and 12 to 17).
/// </summary>
public sealed class MemberTypeEndpointsTests
{
    private const string MemberTypesRoute = "/api/v1/member-types";
    private const string GoldLimitsRoute = "/api/v1/member-types/GOLD/limits";

    /// <summary>The properties of NewMemberType with the code of each, in the order of the table of brief 004, part 3.</summary>
    private static readonly (string Property, string Code)[] AddFields =
    [
        ("name", "member_types.invalid_name"),
        ("bookLimit", "member_types.invalid_book_limit"),
        ("enrolmentFee", "member_types.invalid_enrolment_fee"),
        ("membershipMonths", "member_types.invalid_membership_months"),
        ("loanDays", "member_types.invalid_loan_days"),
        ("renewals", "member_types.invalid_renewals"),
        ("renewalDays", "member_types.invalid_renewal_days"),
        ("finePerDay", "member_types.invalid_fine_per_day"),
    ];

    private static JsonObject ValidAddBody() => JsonBody("""
        {"name":"3-book member","bookLimit":3,"enrolmentFee":10,"membershipMonths":12,"loanDays":21,"renewals":2,"renewalDays":14,"finePerDay":0.5}
        """);

    private static JsonObject ValidLimitsBody() => JsonBody("""
        {"bookLimit":3,"loanDays":21,"renewals":2,"renewalDays":14,"finePerDay":0.5}
        """);

    // ---- The list ----

    [Fact]
    public async Task Behavior_004_01_returns_each_member_type_with_its_six_new_values()
    {
        var koha = new FakeMemberTypeGateways
        {
            Categories = ListGatewayResult<PatronCategory>.Listed(
            [
                new PatronCategory("GOLD", "Gold", 30m, IsStaff: false, MembershipMonths: 12),
                new PatronCategory("FREE", "Free member", 0m, IsStaff: false),
                new PatronCategory("STAFF", "Staff", 0m, IsStaff: true),
            ]),
            Rules = ListGatewayResult<MemberTypeRuleEntry>.Listed(
                [new MemberTypeRuleEntry("GOLD", new StoredMemberTypeLimits(3, 21, 2, 14, 0.5m))]),
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync(MemberTypesRoute, Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertJson(
            """
            [
              {"id":"FREE","name":"Free member","enrolmentFee":0,"membershipMonths":null,"bookLimit":null,"loanDays":null,"renewals":null,"renewalDays":null,"finePerDay":null},
              {"id":"GOLD","name":"Gold","enrolmentFee":30,"membershipMonths":12,"bookLimit":3,"loanDays":21,"renewals":2,"renewalDays":14,"finePerDay":0.5}
            ]
            """,
            await response.Content.ReadAsStringAsync(Cancellation));
        Assert.Equal(["categories", "rules"], koha.Calls);
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(ListOutcome.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData(ListOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Behavior_004_03_masks_each_failure_of_the_rules_and_returns_no_list(ListOutcome outcome, HttpStatusCode status)
    {
        await using var factory = HostWith(new FakeMemberTypeGateways { Rules = ListGatewayResult<MemberTypeRuleEntry>.Failed(outcome) });

        using var response = await factory.CreateStaffClient().GetAsync(MemberTypesRoute, Cancellation);

        await ProblemAssert.IsMaskedAsync(response, status);
        AssertLoggedFailureOf(factory, "members.list_types");
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(ListOutcome.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData(ListOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Behavior_004_03_masks_a_failure_of_the_categories_and_does_not_read_the_rules(ListOutcome outcome, HttpStatusCode status)
    {
        var koha = new FakeMemberTypeGateways { Categories = ListGatewayResult<PatronCategory>.Failed(outcome) };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync(MemberTypesRoute, Cancellation);

        await ProblemAssert.IsMaskedAsync(response, status);
        Assert.Equal(["categories"], koha.Calls);
    }

    // ---- Add ----

    [Fact]
    public async Task Behavior_004_04_returns_201_with_the_new_member_type_from_the_values_of_the_request()
    {
        var koha = new FakeMemberTypeGateways();
        await using var factory = HostWith(koha);
        var body = ValidAddBody();
        body["name"] = "  3-book member  ";
        body["enrolmentFee"] = JsonNode.Parse("10.50");

        using var response = await PostAsync(factory, body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        AssertJson(
            """{"id":"3BOOKMEMBE","name":"3-book member","enrolmentFee":10.5,"membershipMonths":12,"bookLimit":3,"loanDays":21,"renewals":2,"renewalDays":14,"finePerDay":0.5}""",
            await response.Content.ReadAsStringAsync(Cancellation));
        Assert.Equal(["categories", "create 3BOOKMEMBE", "set 3BOOKMEMBE"], koha.Calls);
    }

    [Fact]
    public async Task Reads_a_body_longer_than_several_blocks_of_16384_bytes_on_both_routes()
    {
        var koha = new FakeMemberTypeGateways();
        await using var factory = HostWith(koha);
        var note = new string('n', 70_000);
        var add = new JsonObject { ["before"] = note };
        foreach (var (name, value) in ValidAddBody())
        {
            add[name] = value?.DeepClone();
        }

        add["after"] = note;
        var limits = new JsonObject { ["before"] = note };
        foreach (var (name, value) in JsonBody("""{"bookLimit":4,"loanDays":7,"renewals":1,"renewalDays":5,"finePerDay":1.25}"""))
        {
            limits[name] = value?.DeepClone();
        }

        limits["after"] = note;

        using var added = await PostAsync(factory, add);
        using var changed = await PutAsync(factory, GoldLimitsRoute, limits);

        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        Assert.Equal(
            (4, 7, 1, 5, 1.25m),
            (koha.SetLimits!.BookLimit, koha.SetLimits.LoanDays, koha.SetLimits.Renewals, koha.SetLimits.RenewalDays, koha.SetLimits.FinePerDay));
    }

    [Fact]
    public async Task Behavior_004_07_sends_the_name_without_the_white_space_around_it()
    {
        var koha = new FakeMemberTypeGateways();
        await using var factory = HostWith(koha);
        var body = ValidAddBody();
        body["name"] = "  3-book member  ";

        using var response = await PostAsync(factory, body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("3-book member", koha.CreatedType!.Name);
    }

    [Fact]
    public async Task Behavior_004_05_ignores_an_unknown_property()
    {
        var koha = new FakeMemberTypeGateways();
        await using var factory = HostWith(koha);
        var body = ValidAddBody();
        body["foo"] = "bar";

        using var response = await PostAsync(factory, body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    /// <summary>
    /// For each field of the add, the JSON values that are not valid (behavior 5): missing, <c>null</c>, the wrong JSON
    /// type, and the cases that the behavior names for the kind of field.
    /// </summary>
    public static TheoryData<string, string?> InvalidAddValues => [.. InvalidValues()];

    private static IEnumerable<(string Property, string? Json)> InvalidValues()
    {
        string?[] names = [null, "null", "5", "[]", "\"\"", "\"   \"", $"\"{new string('a', 51)}\""];
        foreach (var name in names)
        {
            yield return ("name", name);
        }

        foreach (var (property, minimum, maximum) in WholeNumbers)
        {
            string?[] values = [null, "null", "\"3\"", "[]", "true", "1.5", Invariant($"{minimum - 1}"), Invariant($"{maximum + 1}")];
            foreach (var value in values)
            {
                yield return (property, value);
            }
        }

        foreach (var (property, maximum) in Amounts)
        {
            string?[] values = [null, "null", "\"3\"", "[]", "{}", "-0.01", "1.005", Invariant($"{maximum + 0.01m}")];
            foreach (var value in values)
            {
                yield return (property, value);
            }
        }
    }

    private static readonly (string Property, int Minimum, int Maximum)[] WholeNumbers =
    [
        ("bookLimit", 1, 99),
        ("membershipMonths", 1, 120),
        ("loanDays", 1, 365),
        ("renewals", 0, 99),
        ("renewalDays", 1, 365),
    ];

    private static readonly (string Property, decimal Maximum)[] Amounts =
    [
        ("enrolmentFee", 9999.99m),
        ("finePerDay", 999.99m),
    ];

    [Theory]
    [MemberData(nameof(InvalidAddValues))]
    public async Task Behavior_004_05_returns_400_with_the_code_of_an_invalid_field_and_does_not_call_koha(
        string property,
        string? json)
    {
        var koha = new FakeMemberTypeGateways();
        await using var factory = HostWith(koha);
        var body = ValidAddBody();
        if (json is null)
        {
            body.Remove(property);
        }
        else
        {
            body[property] = JsonNode.Parse(json);
        }

        using var response = await PostAsync(factory, body);

        var code = AddFields.Single(field => field.Property == property).Code;
        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, code, TitleOf(code), DetailOf(code));
        Assert.Empty(koha.Calls);
    }

    public static TheoryData<string, string> ValidAddValues
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var (property, minimum, maximum) in WholeNumbers)
            {
                foreach (var value in new[] { "3.0", "3e0", Invariant($"{minimum}"), Invariant($"{maximum}") })
                {
                    data.Add(property, value);
                }
            }

            foreach (var (property, maximum) in Amounts)
            {
                foreach (var value in new[] { "0", "10", "10.50", "10.500", "1e2", Invariant($"{maximum}") })
                {
                    data.Add(property, value);
                }
            }

            data.Add("name", $"\"{new string('a', 50)}\"");
            data.Add("name", "\" a \"");
            return data;
        }
    }

    [Theory]
    [InlineData("\\ud800")]
    [InlineData("Gold\\ud83d")]
    [InlineData("\\udc00Gold")]
    public async Task Behavior_004_05_returns_400_invalid_name_for_a_name_with_an_unpaired_surrogate_and_does_not_call_koha(string escaped)
    {
        var koha = new FakeMemberTypeGateways();
        await using var factory = HostWith(koha);
        var body = ValidAddBody().ToJsonString().Replace("\"3-book member\"", $"\"{escaped}\"", StringComparison.Ordinal);

        using var response = await SendRawAsync(factory, HttpMethod.Post, MemberTypesRoute, body, "application/json");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "member_types.invalid_name",
            "Invalid name",
            "The name must have from 1 to 50 characters.");
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [InlineData("\\ud800")]
    [InlineData("nam\\ud800")]
    [InlineData("\\ud800ookLimit")]
    [InlineData("\\ud83d\\ud83d")]
    public async Task Behavior_004_05_ignores_a_property_whose_name_cannot_be_read_as_text(string escapedName)
    {
        var koha = new FakeMemberTypeGateways();
        await using var factory = HostWith(koha);
        var valid = ValidAddBody().ToJsonString();
        var body = $$"""{{valid[..^1]}},"{{escapedName}}":1}""";

        using var response = await SendRawAsync(factory, HttpMethod.Post, MemberTypesRoute, body, "application/json");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(["categories", "create 3BOOKMEMBE", "set 3BOOKMEMBE"], koha.Calls);
    }

    [Theory]
    [InlineData("\\ud800")]
    [InlineData("nam\\ud800")]
    public async Task Behavior_004_05_judges_the_other_properties_when_a_name_cannot_be_read_as_text(string escapedName)
    {
        var koha = new FakeMemberTypeGateways();
        await using var factory = HostWith(koha);
        var withoutName = ValidAddBody();
        withoutName.Remove("name");
        var body = $$"""{"{{escapedName}}":"Gold",{{withoutName.ToJsonString()[1..]}}""";

        using var response = await SendRawAsync(factory, HttpMethod.Post, MemberTypesRoute, body, "application/json");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "member_types.invalid_name",
            "Invalid name",
            "The name must have from 1 to 50 characters.");
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [InlineData("\\ud800")]
    [InlineData("bookLimi\\ud800")]
    public async Task Behavior_004_13_ignores_a_property_whose_name_cannot_be_read_as_text(string escapedName)
    {
        var koha = new FakeMemberTypeGateways();
        await using var factory = HostWith(koha);
        var withoutBookLimit = ValidLimitsBody();
        withoutBookLimit.Remove("bookLimit");
        var body = $$"""{"{{escapedName}}":3,{{withoutBookLimit.ToJsonString()[1..]}}""";

        using var response = await SendRawAsync(factory, HttpMethod.Put, GoldLimitsRoute, body, "application/json");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "member_types.invalid_book_limit",
            "Invalid book limit",
            "The book limit must be a whole number from 1 to 99.");
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [MemberData(nameof(ValidAddValues))]
    public async Task Behavior_004_05_accepts_each_valid_value_by_its_exact_value(string property, string json)
    {
        await using var factory = HostWith(new FakeMemberTypeGateways());
        var body = ValidAddBody();
        body[property] = JsonNode.Parse(json);

        using var response = await PostAsync(factory, body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    public static TheoryData<string, string?, string?> MalformedBodies => new()
    {
        { "no body", null, null },
        { "empty body", "", "application/json" },
        { "array", "[]", "application/json" },
        { "null", "null", "application/json" },
        { "number", "5", "application/json" },
        { "not JSON", "name=Gold", "application/json" },
        { "truncated JSON", """{"name":"Gol""", "application/json" },
        { "text/plain", ValidAddBody().ToJsonString(), "text/plain" },
        { "no content type", ValidAddBody().ToJsonString(), null },
        { "problem+json", ValidAddBody().ToJsonString(), "application/problem+json" },
    };

    [Theory]
    [MemberData(nameof(MalformedBodies))]
    public async Task Behavior_004_05_returns_400_invalid_request_for_a_body_that_is_not_a_json_object(
        string name,
        string? body,
        string? contentType)
    {
        var koha = new FakeMemberTypeGateways();
        await using var factory = HostWith(koha);

        using var response = await SendRawAsync(factory, HttpMethod.Post, MemberTypesRoute, body, contentType);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "member_types.invalid_request",
            "Invalid request",
            "The request must be a JSON object.");
        Assert.True(koha.Calls.Count == 0, name);
    }

    [Theory]
    [InlineData("application/json; charset=utf-8")]
    [InlineData("Application/JSON")]
    public async Task Accepts_the_content_type_application_json_with_a_parameter_or_in_other_letter_case(string contentType)
    {
        await using var factory = HostWith(new FakeMemberTypeGateways());

        using var response = await SendRawAsync(factory, HttpMethod.Post, MemberTypesRoute, ValidAddBody().ToJsonString(), contentType);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Behavior_004_06_names_the_earlier_field_when_two_are_not_valid()
    {
        await using var factory = HostWith(new FakeMemberTypeGateways());
        var body = ValidAddBody();
        body["bookLimit"] = 0;
        body["loanDays"] = 0;

        using var response = await PostAsync(factory, body);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "member_types.invalid_book_limit",
            "Invalid book limit",
            "The book limit must be a whole number from 1 to 99.");
    }

    [Theory]
    [InlineData("Gold")]
    [InlineData("GOLD")]
    [InlineData("  gold  ")]
    public async Task Behavior_004_08_returns_409_for_a_name_that_a_member_type_has_and_sends_nothing_after_the_read(string name)
    {
        var koha = new FakeMemberTypeGateways();
        await using var factory = HostWith(koha);
        var body = ValidAddBody();
        body["name"] = name;

        using var response = await PostAsync(factory, body);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.Conflict,
            "member_types.name_taken",
            "Name already used",
            "Another member type already has this name.");
        Assert.Equal(["categories"], koha.Calls);
        Assert.DoesNotContain(factory.Logs.Entries, entry => entry.Level >= LogLevel.Error);
    }

    [Theory]
    [InlineData("read", HttpStatusCode.InternalServerError, MemberTypeWriteOutcome.AuthenticationFailed)]
    [InlineData("read", HttpStatusCode.BadGateway, MemberTypeWriteOutcome.InvalidResponse)]
    [InlineData("read", HttpStatusCode.ServiceUnavailable, MemberTypeWriteOutcome.Unavailable)]
    [InlineData("create", HttpStatusCode.InternalServerError, MemberTypeWriteOutcome.AuthenticationFailed)]
    [InlineData("create", HttpStatusCode.BadGateway, MemberTypeWriteOutcome.InvalidResponse)]
    [InlineData("create", HttpStatusCode.ServiceUnavailable, MemberTypeWriteOutcome.Unavailable)]
    [InlineData("rules", HttpStatusCode.InternalServerError, MemberTypeWriteOutcome.AuthenticationFailed)]
    [InlineData("rules", HttpStatusCode.BadGateway, MemberTypeWriteOutcome.InvalidResponse)]
    [InlineData("rules", HttpStatusCode.ServiceUnavailable, MemberTypeWriteOutcome.Unavailable)]
    public async Task Behavior_004_10_masks_each_koha_failure_of_an_add_and_logs_the_operation(
        string step,
        HttpStatusCode status,
        MemberTypeWriteOutcome outcome)
    {
        var koha = new FakeMemberTypeGateways();
        switch (step)
        {
            case "read":
                koha.Categories = ListGatewayResult<PatronCategory>.Failed(ListOutcomeOf(outcome));
                break;
            case "create":
                koha.Created = outcome;
                break;
            default:
                koha.Set = outcome;
                break;
        }

        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, ValidAddBody());

        await ProblemAssert.IsMaskedAsync(response, status);
        AssertLoggedFailureOf(factory, "member_types.add");
        Assert.Equal(
            step switch
            {
                "read" => ["categories"],
                "create" => ["categories", "create 3BOOKMEMBE"],
                _ => ["categories", "create 3BOOKMEMBE", "set 3BOOKMEMBE"],
            },
            koha.Calls);
    }

    // ---- Change ----

    [Fact]
    public async Task Behavior_004_12_returns_204_without_a_body_and_sets_the_five_limits()
    {
        var koha = new FakeMemberTypeGateways();
        await using var factory = HostWith(koha);

        using var response = await PutAsync(factory, GoldLimitsRoute, JsonBody("""{"bookLimit":4,"loanDays":7,"renewals":1,"renewalDays":5,"finePerDay":1.25}"""));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(Cancellation));
        Assert.Equal(["categories", "set GOLD"], koha.Calls);
        Assert.Equal(
            (4, 7, 1, 5, 1.25m),
            (koha.SetLimits!.BookLimit, koha.SetLimits.LoanDays, koha.SetLimits.Renewals, koha.SetLimits.RenewalDays, koha.SetLimits.FinePerDay));
    }

    public static TheoryData<string, string?> InvalidLimitValues =>
        [.. InvalidValues().Where(value => value.Property is not ("name" or "enrolmentFee" or "membershipMonths"))];

    [Theory]
    [MemberData(nameof(InvalidLimitValues))]
    public async Task Behavior_004_13_returns_400_with_the_code_of_an_invalid_limit_and_does_not_call_koha(string property, string? json)
    {
        var koha = new FakeMemberTypeGateways();
        await using var factory = HostWith(koha);
        var body = ValidLimitsBody();
        if (json is null)
        {
            body.Remove(property);
        }
        else
        {
            body[property] = JsonNode.Parse(json);
        }

        using var response = await PutAsync(factory, GoldLimitsRoute, body);

        var code = AddFields.Single(field => field.Property == property).Code;
        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, code, TitleOf(code), DetailOf(code));
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [InlineData("bookLimit", "3e0")]
    [InlineData("loanDays", "2.1e1")]
    [InlineData("renewals", "0")]
    [InlineData("renewalDays", "14.0")]
    [InlineData("finePerDay", "10.500")]
    [InlineData("finePerDay", "1e2")]
    public async Task Behavior_004_13_accepts_each_valid_limit_by_its_exact_value(string property, string json)
    {
        await using var factory = HostWith(new FakeMemberTypeGateways());
        var body = ValidLimitsBody();
        body[property] = JsonNode.Parse(json);

        using var response = await PutAsync(factory, GoldLimitsRoute, body);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Behavior_004_13_names_the_earlier_limit_when_two_are_not_valid()
    {
        await using var factory = HostWith(new FakeMemberTypeGateways());
        var body = ValidLimitsBody();
        body["bookLimit"] = 0;
        body["loanDays"] = 0;

        using var response = await PutAsync(factory, GoldLimitsRoute, body);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "member_types.invalid_book_limit",
            "Invalid book limit",
            "The book limit must be a whole number from 1 to 99.");
    }

    [Theory]
    [InlineData("""{"name":"Another","enrolmentFee":5}""")]
    [InlineData("""{"name":5,"enrolmentFee":"abc","membershipMonths":-1,"foo":"bar"}""")]
    public async Task Behavior_004_13_ignores_name_enrolment_fee_and_other_properties_in_a_valid_body(string extra)
    {
        var koha = new FakeMemberTypeGateways();
        await using var factory = HostWith(koha);
        var body = ValidLimitsBody();
        foreach (var (name, value) in JsonBody(extra))
        {
            body[name] = value?.DeepClone();
        }

        using var response = await PutAsync(factory, GoldLimitsRoute, body);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(["categories", "set GOLD"], koha.Calls);
        Assert.Equal(
            (3, 21, 2, 14, 0.5m),
            (koha.SetLimits!.BookLimit, koha.SetLimits.LoanDays, koha.SetLimits.Renewals, koha.SetLimits.RenewalDays, koha.SetLimits.FinePerDay));
    }

    [Fact]
    public async Task Behavior_004_13_ignores_a_name_with_an_unpaired_surrogate_on_the_limits_route()
    {
        var koha = new FakeMemberTypeGateways();
        await using var factory = HostWith(koha);
        var body = """{"name":"\ud800","bookLimit":3,"loanDays":21,"renewals":2,"renewalDays":14,"finePerDay":0.5}""";

        using var response = await SendRawAsync(factory, HttpMethod.Put, GoldLimitsRoute, body, "application/json");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(["categories", "set GOLD"], koha.Calls);
    }

    public static TheoryData<string, string?, string?> MalformedLimitBodies => new()
    {
        { "no body", null, null },
        { "empty body", "", "application/json" },
        { "array", "[]", "application/json" },
        { "null", "null", "application/json" },
        { "not JSON", "bookLimit=3", "application/json" },
        { "text/plain", ValidLimitsBody().ToJsonString(), "text/plain" },
        { "no content type", ValidLimitsBody().ToJsonString(), null },
    };

    [Theory]
    [MemberData(nameof(MalformedLimitBodies))]
    public async Task Behavior_004_13_returns_400_invalid_request_for_a_body_that_is_not_a_json_object(
        string name,
        string? body,
        string? contentType)
    {
        var koha = new FakeMemberTypeGateways();
        await using var factory = HostWith(koha);

        using var response = await SendRawAsync(factory, HttpMethod.Put, GoldLimitsRoute, body, contentType);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "member_types.invalid_request",
            "Invalid request",
            "The request must be a JSON object.");
        Assert.True(koha.Calls.Count == 0, name);
    }

    [Theory]
    [InlineData("UNKNOWN")]
    [InlineData("STAFF")]
    [InlineData("gold")]
    [InlineData("%E4%BC%9A%E5%91%98")]
    public async Task Behavior_004_14_returns_404_for_an_id_that_no_member_type_has_and_does_not_send_the_rules(string id)
    {
        var koha = new FakeMemberTypeGateways();
        await using var factory = HostWith(koha);

        using var response = await PutAsync(factory, $"{MemberTypesRoute}/{id}/limits", ValidLimitsBody());

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.NotFound,
            "member_types.not_found",
            "Member type not found",
            "No member type was found with this identifier.");
        Assert.Equal(["categories"], koha.Calls);
    }

    [Fact]
    public async Task An_empty_id_matches_no_route()
    {
        var koha = new FakeMemberTypeGateways();
        await using var factory = HostWith(koha);

        using var response = await PutAsync(factory, $"{MemberTypesRoute}//limits", ValidLimitsBody());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not_found", (await ReadJsonAsync(response)).GetProperty("code").GetString());
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [InlineData("read", HttpStatusCode.InternalServerError, MemberTypeWriteOutcome.AuthenticationFailed)]
    [InlineData("read", HttpStatusCode.BadGateway, MemberTypeWriteOutcome.InvalidResponse)]
    [InlineData("read", HttpStatusCode.ServiceUnavailable, MemberTypeWriteOutcome.Unavailable)]
    [InlineData("rules", HttpStatusCode.InternalServerError, MemberTypeWriteOutcome.AuthenticationFailed)]
    [InlineData("rules", HttpStatusCode.BadGateway, MemberTypeWriteOutcome.InvalidResponse)]
    [InlineData("rules", HttpStatusCode.ServiceUnavailable, MemberTypeWriteOutcome.Unavailable)]
    public async Task Behavior_004_15_masks_each_koha_failure_of_a_change_and_logs_the_operation(
        string step,
        HttpStatusCode status,
        MemberTypeWriteOutcome outcome)
    {
        var koha = new FakeMemberTypeGateways();
        if (step == "read")
        {
            koha.Categories = ListGatewayResult<PatronCategory>.Failed(ListOutcomeOf(outcome));
        }
        else
        {
            koha.Set = outcome;
        }

        await using var factory = HostWith(koha);

        using var response = await PutAsync(factory, GoldLimitsRoute, ValidLimitsBody());

        await ProblemAssert.IsMaskedAsync(response, status);
        AssertLoggedFailureOf(factory, "member_types.set_limits");
        Assert.Equal(step == "read" ? ["categories"] : ["categories", "set GOLD"], koha.Calls);
    }

    // ---- Add member ----

    [Fact]
    public async Task Behavior_004_17_an_add_of_a_member_does_not_read_the_circulation_rules()
    {
        var koha = new FakeMemberGateways();
        await using var factory = new ApiTestHostFactory(services =>
        {
            services.RemoveAll<IListPatronCategoriesGateway>();
            services.RemoveAll<IListMemberGroupsGateway>();
            services.RemoveAll<IAddMemberGateway>();
            services.RemoveAll<IListMemberTypeLimitsGateway>();
            services.AddSingleton<IListPatronCategoriesGateway>(koha);
            services.AddSingleton<IListMemberGroupsGateway>(koha);
            services.AddSingleton<IAddMemberGateway>(koha);
            services.AddSingleton<IListMemberTypeLimitsGateway>(koha);
        });
        var member = JsonBody("""
            {"firstName":"Mei Ling","lastName":"Tan","dateEnrolled":"2026-12-04","expiryDate":"2027-12-04","memberTypeId":"FEE","groupId":"FAMILY","gender":"female","ic":"900101-01-1234","mobile":"012-345 6789"}
            """);

        using var response = await factory.CreateStaffClient().PostAsync(
            "/api/v1/members",
            new StringContent(member.ToJsonString(), Encoding.UTF8, "application/json"),
            Cancellation);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(0, koha.RuleReads);
    }

    // ---- Wiring ----

    [Fact]
    public async Task The_unmodified_host_resolves_the_member_type_gateways_and_use_cases()
    {
        await using var factory = new ApiTestHostFactory();
        _ = factory.Server;
        using var scope = factory.Services.CreateScope();
        var services = scope.ServiceProvider;

        Assert.Equal("KohaAddPatronCategoryAdapter", services.GetRequiredService<IAddPatronCategoryGateway>().GetType().Name);
        Assert.Equal("KohaMemberTypeLimitsAdapter", services.GetRequiredService<IListMemberTypeLimitsGateway>().GetType().Name);
        Assert.Equal("KohaMemberTypeLimitsAdapter", services.GetRequiredService<ISetMemberTypeLimitsGateway>().GetType().Name);
        Assert.Equal("AddMemberTypeUseCase", services.GetRequiredService<IAddMemberTypeUseCase>().GetType().Name);
        Assert.Equal("SetMemberTypeLimitsUseCase", services.GetRequiredService<ISetMemberTypeLimitsUseCase>().GetType().Name);
        Assert.Equal("ListMemberTypesUseCase", services.GetRequiredService<IListMemberTypesUseCase>().GetType().Name);
    }

    // ---- Helpers ----

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static string Invariant(FormattableString value) => value.ToString(CultureInfo.InvariantCulture);

    private static ListOutcome ListOutcomeOf(MemberTypeWriteOutcome outcome) => outcome switch
    {
        MemberTypeWriteOutcome.AuthenticationFailed => ListOutcome.AuthenticationFailed,
        MemberTypeWriteOutcome.InvalidResponse => ListOutcome.InvalidResponse,
        _ => ListOutcome.Unavailable,
    };

    private static void AssertLoggedFailureOf(ApiTestHostFactory factory, string operation) =>
        Assert.Contains(
            factory.Logs.Entries,
            entry => entry.Level == LogLevel.Error && Equals(operation, entry.Values.GetValueOrDefault("Operation")));

    private static string TitleOf(string code) => code switch
    {
        "member_types.invalid_name" => "Invalid name",
        "member_types.invalid_book_limit" => "Invalid book limit",
        "member_types.invalid_enrolment_fee" => "Invalid enrolment fee",
        "member_types.invalid_membership_months" => "Invalid membership length",
        "member_types.invalid_loan_days" => "Invalid loan days",
        "member_types.invalid_renewals" => "Invalid renewals",
        "member_types.invalid_renewal_days" => "Invalid renewal days",
        "member_types.invalid_fine_per_day" => "Invalid fine per day",
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, null),
    };

    private static string DetailOf(string code) => code switch
    {
        "member_types.invalid_name" => "The name must have from 1 to 50 characters.",
        "member_types.invalid_book_limit" => "The book limit must be a whole number from 1 to 99.",
        "member_types.invalid_enrolment_fee" => "The enrolment fee must be an amount from 0 to 9999.99, with at most two decimal places.",
        "member_types.invalid_membership_months" => "The membership length must be a whole number of months from 1 to 120.",
        "member_types.invalid_loan_days" => "The loan days must be a whole number from 1 to 365.",
        "member_types.invalid_renewals" => "The renewals must be a whole number from 0 to 99.",
        "member_types.invalid_renewal_days" => "The renewal days must be a whole number from 1 to 365.",
        "member_types.invalid_fine_per_day" => "The fine per day must be an amount from 0 to 999.99, with at most two decimal places.",
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, null),
    };

    private static ApiTestHostFactory HostWith(FakeMemberTypeGateways koha) =>
        new(services =>
        {
            services.RemoveAll<IListPatronCategoriesGateway>();
            services.RemoveAll<IListMemberTypeLimitsGateway>();
            services.RemoveAll<IAddPatronCategoryGateway>();
            services.RemoveAll<ISetMemberTypeLimitsGateway>();
            services.AddSingleton<IListPatronCategoriesGateway>(koha);
            services.AddSingleton<IListMemberTypeLimitsGateway>(koha);
            services.AddSingleton<IAddPatronCategoryGateway>(koha);
            services.AddSingleton<ISetMemberTypeLimitsGateway>(koha);
        });

    private static JsonObject JsonBody(string json) => JsonNode.Parse(json)!.AsObject();

    private static Task<HttpResponseMessage> PostAsync(ApiTestHostFactory factory, JsonObject body) =>
        factory.CreateStaffClient().PostAsync(
            MemberTypesRoute,
            new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
            Cancellation);

    private static Task<HttpResponseMessage> PutAsync(ApiTestHostFactory factory, string route, JsonObject body) =>
        factory.CreateStaffClient().PutAsync(
            route,
            new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
            Cancellation);

    private static async Task<HttpResponseMessage> SendRawAsync(
        ApiTestHostFactory factory,
        HttpMethod method,
        string route,
        string? body,
        string? contentType)
    {
        using var content = body is null ? null : new ByteArrayContent(Encoding.UTF8.GetBytes(body));
        if (content is not null && contentType is not null)
        {
            content.Headers.TryAddWithoutValidation("Content-Type", contentType);
        }

        using var request = new HttpRequestMessage(method, route) { Content = content };
        return await factory.CreateStaffClient().SendAsync(request, Cancellation);
    }

    private static void AssertJson(string expected, string actual) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), JsonNode.Parse(actual)), actual);

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(Cancellation)).RootElement.Clone();
}
