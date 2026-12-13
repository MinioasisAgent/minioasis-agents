using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Minioasis.Api.Tests.Patrons.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Api.Tests.Patrons.Endpoints;

/// <summary>
/// The three routes of patron types at the HTTP boundary (brief 004, part 3; behaviors 1, 3 to 10, and 12 to 17).
/// </summary>
public sealed class PatronTypeEndpointsTests
{
    private const string PatronTypesRoute = "/api/v1/patron-types";
    private const string GoldLimitsRoute = "/api/v1/patron-types/GOLD/limits";

    /// <summary>The properties of NewPatronType with the code of each, in the order of the table of brief 004, part 3.</summary>
    private static readonly (string Property, string Code)[] AddFields =
    [
        ("name", "patron_types.invalid_name"),
        ("bookLimit", "patron_types.invalid_book_limit"),
        ("enrolmentFee", "patron_types.invalid_enrolment_fee"),
        ("membershipMonths", "patron_types.invalid_membership_months"),
        ("loanDays", "patron_types.invalid_loan_days"),
        ("renewals", "patron_types.invalid_renewals"),
        ("renewalDays", "patron_types.invalid_renewal_days"),
        ("finePerDay", "patron_types.invalid_fine_per_day"),
        ("reservationsAllowed", "patron_types.invalid_reservations"),
        ("pickupDays", "patron_types.invalid_pickup_days"),
        ("deposit", "patron_types.invalid_deposit"),
    ];

    private static JsonObject ValidAddBody() => JsonBody("""
        {"name":"3-book patron","bookLimit":3,"enrolmentFee":10,"membershipMonths":12,"loanDays":21,"renewals":2,"renewalDays":14,"finePerDay":0.5,"reservationsAllowed":5,"pickupDays":3,"deposit":50}
        """);

    private static JsonObject ValidLimitsBody() => JsonBody("""
        {"bookLimit":3,"loanDays":21,"renewals":2,"renewalDays":14,"finePerDay":0.5,"reservationsAllowed":5,"pickupDays":3}
        """);

    // ---- The list ----

    [Fact]
    public async Task Behavior_004_01_returns_each_patron_type_with_its_six_new_values()
    {
        var koha = new FakePatronTypeGateways
        {
            Categories = ListGatewayResult<PatronCategory>.Listed(
            [
                new PatronCategory("GOLD", "Gold", 30m, IsStaff: false, MembershipMonths: 12, Deposit: 50),
                new PatronCategory("FREE", "Free patron", 0m, IsStaff: false),
                new PatronCategory("STAFF", "Staff", 0m, IsStaff: true),
            ]),
            Rules = ListGatewayResult<PatronTypeRuleEntry>.Listed(
                [new PatronTypeRuleEntry("GOLD", new StoredPatronTypeLimits(3, 21, 2, 14, 0.5m, 5, 3))]),
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync(PatronTypesRoute, Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertJson(
            """
            [
              {"id":"FREE","name":"Free patron","enrolmentFee":0,"membershipMonths":null,"newMembershipEnd":null,"bookLimit":null,"loanDays":null,"renewals":null,"renewalDays":null,"finePerDay":null,"reservationsAllowed":null,"pickupDays":null,"deposit":null},
              {"id":"GOLD","name":"Gold","enrolmentFee":30,"membershipMonths":12,"newMembershipEnd":"2027-12-11","bookLimit":3,"loanDays":21,"renewals":2,"renewalDays":14,"finePerDay":0.5,"reservationsAllowed":5,"pickupDays":3,"deposit":50}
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
        await using var factory = HostWith(new FakePatronTypeGateways { Rules = ListGatewayResult<PatronTypeRuleEntry>.Failed(outcome) });

        using var response = await factory.CreateStaffClient().GetAsync(PatronTypesRoute, Cancellation);

        await ProblemAssert.IsMaskedAsync(response, status);
        AssertLoggedFailureOf(factory, "patrons.list_types");
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(ListOutcome.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData(ListOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Behavior_004_03_masks_a_failure_of_the_categories_and_does_not_read_the_rules(ListOutcome outcome, HttpStatusCode status)
    {
        var koha = new FakePatronTypeGateways { Categories = ListGatewayResult<PatronCategory>.Failed(outcome) };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync(PatronTypesRoute, Cancellation);

        await ProblemAssert.IsMaskedAsync(response, status);
        Assert.Equal(["categories"], koha.Calls);
    }

    // ---- Add ----

    [Fact]
    public async Task Behavior_004_04_returns_201_with_the_new_patron_type_from_the_values_of_the_request()
    {
        var koha = new FakePatronTypeGateways();
        await using var factory = HostWith(koha);
        var body = ValidAddBody();
        body["name"] = "  3-book patron  ";
        body["enrolmentFee"] = JsonNode.Parse("10.50");

        using var response = await PostAsync(factory, body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        AssertJson(
            """{"id":"3BOOKPATRO","name":"3-book patron","enrolmentFee":10.5,"membershipMonths":12,"newMembershipEnd":"2027-12-11","bookLimit":3,"loanDays":21,"renewals":2,"renewalDays":14,"finePerDay":0.5,"reservationsAllowed":5,"pickupDays":3,"deposit":50}""",
            await response.Content.ReadAsStringAsync(Cancellation));
        Assert.Equal(["categories", "create 3BOOKPATRO", "set 3BOOKPATRO"], koha.Calls);
        Assert.Equal(50, koha.CreatedType!.Deposit);
    }

    [Fact]
    public async Task Reads_a_body_longer_than_several_blocks_of_16384_bytes_on_both_routes()
    {
        var koha = new FakePatronTypeGateways();
        await using var factory = HostWith(koha);
        var note = new string('n', 70_000);
        var add = new JsonObject { ["before"] = note };
        foreach (var (name, value) in ValidAddBody())
        {
            add[name] = value?.DeepClone();
        }

        add["after"] = note;
        var limits = new JsonObject { ["before"] = note };
        foreach (var (name, value) in JsonBody("""{"bookLimit":4,"loanDays":7,"renewals":1,"renewalDays":5,"finePerDay":1.25,"reservationsAllowed":0,"pickupDays":99}"""))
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
        var koha = new FakePatronTypeGateways();
        await using var factory = HostWith(koha);
        var body = ValidAddBody();
        body["name"] = "  3-book patron  ";

        using var response = await PostAsync(factory, body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("3-book patron", koha.CreatedType!.Name);
    }

    [Fact]
    public async Task Behavior_004_05_ignores_an_unknown_property()
    {
        var koha = new FakePatronTypeGateways();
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

        // Rule 7 of brief 028: 1 and 12 are the only valid membership lengths.
        string?[] months = [null, "null", "\"12\"", "[]", "true", "1.5", "0", "2", "6", "11", "13", "24", "120"];
        foreach (var value in months)
        {
            yield return ("membershipMonths", value);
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
        ("loanDays", 1, 365),
        ("renewals", 0, 99),
        ("renewalDays", 1, 365),
        ("reservationsAllowed", 0, 99),
        ("pickupDays", 1, 99),
        ("deposit", 0, 99999),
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
        var koha = new FakePatronTypeGateways();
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

            foreach (var value in new[] { "1", "12", "12.0", "1e0" })
            {
                data.Add("membershipMonths", value);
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
        var koha = new FakePatronTypeGateways();
        await using var factory = HostWith(koha);
        var body = ValidAddBody().ToJsonString().Replace("\"3-book patron\"", $"\"{escaped}\"", StringComparison.Ordinal);

        using var response = await SendRawAsync(factory, HttpMethod.Post, PatronTypesRoute, body, "application/json");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "patron_types.invalid_name",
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
        var koha = new FakePatronTypeGateways();
        await using var factory = HostWith(koha);
        var valid = ValidAddBody().ToJsonString();
        var body = $$"""{{valid[..^1]}},"{{escapedName}}":1}""";

        using var response = await SendRawAsync(factory, HttpMethod.Post, PatronTypesRoute, body, "application/json");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(["categories", "create 3BOOKPATRO", "set 3BOOKPATRO"], koha.Calls);
    }

    [Theory]
    [InlineData("\\ud800")]
    [InlineData("nam\\ud800")]
    public async Task Behavior_004_05_judges_the_other_properties_when_a_name_cannot_be_read_as_text(string escapedName)
    {
        var koha = new FakePatronTypeGateways();
        await using var factory = HostWith(koha);
        var withoutName = ValidAddBody();
        withoutName.Remove("name");
        var body = $$"""{"{{escapedName}}":"Gold",{{withoutName.ToJsonString()[1..]}}""";

        using var response = await SendRawAsync(factory, HttpMethod.Post, PatronTypesRoute, body, "application/json");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "patron_types.invalid_name",
            "Invalid name",
            "The name must have from 1 to 50 characters.");
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [InlineData("\\ud800")]
    [InlineData("bookLimi\\ud800")]
    public async Task Behavior_004_13_ignores_a_property_whose_name_cannot_be_read_as_text(string escapedName)
    {
        var koha = new FakePatronTypeGateways();
        await using var factory = HostWith(koha);
        var withoutBookLimit = ValidLimitsBody();
        withoutBookLimit.Remove("bookLimit");
        var body = $$"""{"{{escapedName}}":3,{{withoutBookLimit.ToJsonString()[1..]}}""";

        using var response = await SendRawAsync(factory, HttpMethod.Put, GoldLimitsRoute, body, "application/json");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "patron_types.invalid_book_limit",
            "Invalid book limit",
            "The book limit must be a whole number from 1 to 99.");
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [MemberData(nameof(ValidAddValues))]
    public async Task Behavior_004_05_accepts_each_valid_value_by_its_exact_value(string property, string json)
    {
        await using var factory = HostWith(new FakePatronTypeGateways());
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
        var koha = new FakePatronTypeGateways();
        await using var factory = HostWith(koha);

        using var response = await SendRawAsync(factory, HttpMethod.Post, PatronTypesRoute, body, contentType);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "patron_types.invalid_request",
            "Invalid request",
            "The request must be a JSON object.");
        Assert.True(koha.Calls.Count == 0, name);
    }

    [Theory]
    [InlineData("application/json; charset=utf-8")]
    [InlineData("Application/JSON")]
    public async Task Accepts_the_content_type_application_json_with_a_parameter_or_in_other_letter_case(string contentType)
    {
        await using var factory = HostWith(new FakePatronTypeGateways());

        using var response = await SendRawAsync(factory, HttpMethod.Post, PatronTypesRoute, ValidAddBody().ToJsonString(), contentType);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Behavior_004_06_names_the_earlier_field_when_two_are_not_valid()
    {
        await using var factory = HostWith(new FakePatronTypeGateways());
        var body = ValidAddBody();
        body["bookLimit"] = 0;
        body["loanDays"] = 0;

        using var response = await PostAsync(factory, body);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "patron_types.invalid_book_limit",
            "Invalid book limit",
            "The book limit must be a whole number from 1 to 99.");
    }

    [Theory]
    [InlineData("Gold")]
    [InlineData("GOLD")]
    [InlineData("  gold  ")]
    public async Task Behavior_004_08_returns_409_for_a_name_that_a_patron_type_has_and_sends_nothing_after_the_read(string name)
    {
        var koha = new FakePatronTypeGateways();
        await using var factory = HostWith(koha);
        var body = ValidAddBody();
        body["name"] = name;

        using var response = await PostAsync(factory, body);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.Conflict,
            "patron_types.name_taken",
            "Name already used",
            "Another patron type already has this name.");
        Assert.Equal(["categories"], koha.Calls);
        Assert.DoesNotContain(factory.Logs.Entries, entry => entry.Level >= LogLevel.Error);
    }

    [Theory]
    [InlineData("read", HttpStatusCode.InternalServerError, PatronTypeWriteOutcome.AuthenticationFailed)]
    [InlineData("read", HttpStatusCode.BadGateway, PatronTypeWriteOutcome.InvalidResponse)]
    [InlineData("read", HttpStatusCode.ServiceUnavailable, PatronTypeWriteOutcome.Unavailable)]
    [InlineData("create", HttpStatusCode.InternalServerError, PatronTypeWriteOutcome.AuthenticationFailed)]
    [InlineData("create", HttpStatusCode.BadGateway, PatronTypeWriteOutcome.InvalidResponse)]
    [InlineData("create", HttpStatusCode.ServiceUnavailable, PatronTypeWriteOutcome.Unavailable)]
    [InlineData("rules", HttpStatusCode.InternalServerError, PatronTypeWriteOutcome.AuthenticationFailed)]
    [InlineData("rules", HttpStatusCode.BadGateway, PatronTypeWriteOutcome.InvalidResponse)]
    [InlineData("rules", HttpStatusCode.ServiceUnavailable, PatronTypeWriteOutcome.Unavailable)]
    public async Task Behavior_004_10_masks_each_koha_failure_of_an_add_and_logs_the_operation(
        string step,
        HttpStatusCode status,
        PatronTypeWriteOutcome outcome)
    {
        var koha = new FakePatronTypeGateways();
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
        AssertLoggedFailureOf(factory, "patron_types.add");
        Assert.Equal(
            step switch
            {
                "read" => ["categories"],
                "create" => ["categories", "create 3BOOKPATRO"],
                _ => ["categories", "create 3BOOKPATRO", "set 3BOOKPATRO"],
            },
            koha.Calls);
    }

    // ---- Change ----

    [Fact]
    public async Task Behavior_004_12_and_023_10_returns_204_without_a_body_and_sets_the_seven_limits()
    {
        var koha = new FakePatronTypeGateways();
        await using var factory = HostWith(koha);

        using var response = await PutAsync(factory, GoldLimitsRoute, JsonBody("""{"bookLimit":4,"loanDays":7,"renewals":1,"renewalDays":5,"finePerDay":1.25,"reservationsAllowed":0,"pickupDays":99}"""));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(Cancellation));
        Assert.Equal(["categories", "rules", "set GOLD"], koha.Calls);
        Assert.Equal(
            (4, 7, 1, 5, 1.25m),
            (koha.SetLimits!.BookLimit, koha.SetLimits.LoanDays, koha.SetLimits.Renewals, koha.SetLimits.RenewalDays, koha.SetLimits.FinePerDay));
        Assert.Equal((0, 99), (koha.SetLimits.ReservationsAllowed, koha.SetLimits.PickupDays));
    }

    public static TheoryData<string, string?> InvalidLimitValues =>
        [.. InvalidValues().Where(value => value.Property is not ("name" or "enrolmentFee" or "membershipMonths" or "deposit"))];

    [Theory]
    [MemberData(nameof(InvalidLimitValues))]
    public async Task Behavior_004_13_returns_400_with_the_code_of_an_invalid_limit_and_does_not_call_koha(string property, string? json)
    {
        var koha = new FakePatronTypeGateways();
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
        await using var factory = HostWith(new FakePatronTypeGateways());
        var body = ValidLimitsBody();
        body[property] = JsonNode.Parse(json);

        using var response = await PutAsync(factory, GoldLimitsRoute, body);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Behavior_004_13_names_the_earlier_limit_when_two_are_not_valid()
    {
        await using var factory = HostWith(new FakePatronTypeGateways());
        var body = ValidLimitsBody();
        body["bookLimit"] = 0;
        body["loanDays"] = 0;

        using var response = await PutAsync(factory, GoldLimitsRoute, body);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "patron_types.invalid_book_limit",
            "Invalid book limit",
            "The book limit must be a whole number from 1 to 99.");
    }

    [Theory]
    [InlineData("""{"name":"Another","enrolmentFee":5}""")]
    [InlineData("""{"name":5,"enrolmentFee":"abc","membershipMonths":-1,"foo":"bar"}""")]
    public async Task Behavior_004_13_ignores_name_enrolment_fee_and_other_properties_in_a_valid_body(string extra)
    {
        var koha = new FakePatronTypeGateways();
        await using var factory = HostWith(koha);
        var body = ValidLimitsBody();
        foreach (var (name, value) in JsonBody(extra))
        {
            body[name] = value?.DeepClone();
        }

        using var response = await PutAsync(factory, GoldLimitsRoute, body);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(["categories", "rules", "set GOLD"], koha.Calls);
        Assert.Equal(
            (3, 21, 2, 14, 0.5m),
            (koha.SetLimits!.BookLimit, koha.SetLimits.LoanDays, koha.SetLimits.Renewals, koha.SetLimits.RenewalDays, koha.SetLimits.FinePerDay));
    }

    [Fact]
    public async Task Behavior_004_13_ignores_a_name_with_an_unpaired_surrogate_on_the_limits_route()
    {
        var koha = new FakePatronTypeGateways();
        await using var factory = HostWith(koha);
        var body = """{"name":"\ud800","bookLimit":3,"loanDays":21,"renewals":2,"renewalDays":14,"finePerDay":0.5,"reservationsAllowed":5,"pickupDays":3}""";

        using var response = await SendRawAsync(factory, HttpMethod.Put, GoldLimitsRoute, body, "application/json");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(["categories", "rules", "set GOLD"], koha.Calls);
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
        var koha = new FakePatronTypeGateways();
        await using var factory = HostWith(koha);

        using var response = await SendRawAsync(factory, HttpMethod.Put, GoldLimitsRoute, body, contentType);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "patron_types.invalid_request",
            "Invalid request",
            "The request must be a JSON object.");
        Assert.True(koha.Calls.Count == 0, name);
    }

    [Theory]
    [InlineData("UNKNOWN")]
    [InlineData("STAFF")]
    [InlineData("gold")]
    [InlineData("%E4%BC%9A%E5%91%98")]
    public async Task Behavior_004_14_returns_404_for_an_id_that_no_patron_type_has_and_does_not_send_the_rules(string id)
    {
        var koha = new FakePatronTypeGateways();
        await using var factory = HostWith(koha);

        using var response = await PutAsync(factory, $"{PatronTypesRoute}/{id}/limits", ValidLimitsBody());

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.NotFound,
            "patron_types.not_found",
            "Patron type not found",
            "No patron type was found with this identifier.");
        Assert.Equal(["categories"], koha.Calls);
    }

    [Fact]
    public async Task An_empty_id_matches_no_route()
    {
        var koha = new FakePatronTypeGateways();
        await using var factory = HostWith(koha);

        using var response = await PutAsync(factory, $"{PatronTypesRoute}//limits", ValidLimitsBody());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not_found", (await ReadJsonAsync(response)).GetProperty("code").GetString());
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [InlineData("read", HttpStatusCode.InternalServerError, PatronTypeWriteOutcome.AuthenticationFailed)]
    [InlineData("read", HttpStatusCode.BadGateway, PatronTypeWriteOutcome.InvalidResponse)]
    [InlineData("read", HttpStatusCode.ServiceUnavailable, PatronTypeWriteOutcome.Unavailable)]
    [InlineData("read rules", HttpStatusCode.InternalServerError, PatronTypeWriteOutcome.AuthenticationFailed)]
    [InlineData("read rules", HttpStatusCode.BadGateway, PatronTypeWriteOutcome.InvalidResponse)]
    [InlineData("read rules", HttpStatusCode.ServiceUnavailable, PatronTypeWriteOutcome.Unavailable)]
    [InlineData("write", HttpStatusCode.InternalServerError, PatronTypeWriteOutcome.AuthenticationFailed)]
    [InlineData("write", HttpStatusCode.BadGateway, PatronTypeWriteOutcome.InvalidResponse)]
    [InlineData("write", HttpStatusCode.ServiceUnavailable, PatronTypeWriteOutcome.Unavailable)]
    public async Task Behavior_004_15_masks_each_koha_failure_of_a_change_and_logs_the_operation(
        string step,
        HttpStatusCode status,
        PatronTypeWriteOutcome outcome)
    {
        var koha = new FakePatronTypeGateways();
        switch (step)
        {
            case "read":
                koha.Categories = ListGatewayResult<PatronCategory>.Failed(ListOutcomeOf(outcome));
                break;
            case "read rules":
                koha.Rules = ListGatewayResult<PatronTypeRuleEntry>.Failed(ListOutcomeOf(outcome));
                break;
            default:
                koha.Set = outcome;
                break;
        }

        await using var factory = HostWith(koha);

        using var response = await PutAsync(factory, GoldLimitsRoute, ValidLimitsBody());

        await ProblemAssert.IsMaskedAsync(response, status);
        AssertLoggedFailureOf(factory, "patron_types.set_limits");
        string[] expected = step switch
        {
            "read" => ["categories"],
            "read rules" => ["categories", "rules"],
            _ => ["categories", "rules", "set GOLD"],
        };
        Assert.Equal(expected, koha.Calls);
    }

    /// <summary>Rule 6 of brief 028: Koha holds 0.50 for GOLD, so a fine of 1.25 is refused and nothing is written.</summary>
    [Fact]
    public async Task Rule_028_6_returns_409_fine_fixed_for_a_different_fine_and_writes_nothing()
    {
        var koha = new FakePatronTypeGateways
        {
            Rules = ListGatewayResult<PatronTypeRuleEntry>.Listed(
                [new PatronTypeRuleEntry("GOLD", new StoredPatronTypeLimits(3, 21, 2, 14, 0.5m, 5, 3))]),
        };
        await using var factory = HostWith(koha);
        var body = ValidLimitsBody();
        body["finePerDay"] = 1.25m;

        using var response = await PutAsync(factory, GoldLimitsRoute, body);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.Conflict,
            "patron_types.fine_fixed",
            "Fine per day cannot be changed",
            "The fine per day of a patron type cannot be changed once it is set.");
        Assert.Equal(["categories", "rules"], koha.Calls);
        Assert.DoesNotContain(factory.Logs.Entries, entry => entry.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task Rule_028_6_accepts_the_fine_that_koha_holds_and_changes_the_other_limits()
    {
        var koha = new FakePatronTypeGateways
        {
            Rules = ListGatewayResult<PatronTypeRuleEntry>.Listed(
                [new PatronTypeRuleEntry("GOLD", new StoredPatronTypeLimits(3, 21, 2, 14, 0.5m, 5, 3))]),
        };
        await using var factory = HostWith(koha);
        var body = ValidLimitsBody();
        body["finePerDay"] = JsonNode.Parse("0.50");
        body["loanDays"] = 7;

        using var response = await PutAsync(factory, GoldLimitsRoute, body);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal((7, 0.5m), (koha.SetLimits!.LoanDays, koha.SetLimits.FinePerDay));
    }

    // ---- Add patron ----

    [Fact]
    public async Task Behavior_004_17_an_add_of_a_patron_does_not_read_the_circulation_rules()
    {
        var koha = new FakePatronGateways();
        await using var factory = new ApiTestHostFactory(services =>
        {
            services.RemoveAll<IListPatronCategoriesGateway>();
            services.RemoveAll<IAddPatronGateway>();
            services.RemoveAll<IListPatronTypeLimitsGateway>();
            services.AddSingleton<IListPatronCategoriesGateway>(koha);
            services.AddSingleton<IAddPatronGateway>(koha);
            services.AddSingleton<IListPatronTypeLimitsGateway>(koha);
        });
        var patron = JsonBody("""
            {"firstName":"Mei Ling","lastName":"Tan","patronTypeId":"FEE","gender":"female","ic":"900101-01-1234","mobile":"012-345 6789"}
            """);

        using var response = await factory.CreateStaffClient().PostAsync(
            "/api/v1/patrons",
            new StringContent(patron.ToJsonString(), Encoding.UTF8, "application/json"),
            Cancellation);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(0, koha.RuleReads);
    }

    // ---- Wiring ----

    [Fact]
    public async Task The_unmodified_host_resolves_the_patron_type_gateways_and_use_cases()
    {
        await using var factory = new ApiTestHostFactory();
        _ = factory.Server;
        using var scope = factory.Services.CreateScope();
        var services = scope.ServiceProvider;

        Assert.Equal("KohaAddPatronCategoryAdapter", services.GetRequiredService<IAddPatronCategoryGateway>().GetType().Name);
        Assert.Equal("KohaPatronTypeLimitsAdapter", services.GetRequiredService<IListPatronTypeLimitsGateway>().GetType().Name);
        Assert.Equal("KohaPatronTypeLimitsAdapter", services.GetRequiredService<ISetPatronTypeLimitsGateway>().GetType().Name);
        Assert.Equal("AddPatronTypeUseCase", services.GetRequiredService<IAddPatronTypeUseCase>().GetType().Name);
        Assert.Equal("SetPatronTypeLimitsUseCase", services.GetRequiredService<ISetPatronTypeLimitsUseCase>().GetType().Name);
        Assert.Equal("ListPatronTypesUseCase", services.GetRequiredService<IListPatronTypesUseCase>().GetType().Name);
    }

    // ---- Helpers ----

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static string Invariant(FormattableString value) => value.ToString(CultureInfo.InvariantCulture);

    private static ListOutcome ListOutcomeOf(PatronTypeWriteOutcome outcome) => outcome switch
    {
        PatronTypeWriteOutcome.AuthenticationFailed => ListOutcome.AuthenticationFailed,
        PatronTypeWriteOutcome.InvalidResponse => ListOutcome.InvalidResponse,
        _ => ListOutcome.Unavailable,
    };

    private static void AssertLoggedFailureOf(ApiTestHostFactory factory, string operation) =>
        Assert.Contains(
            factory.Logs.Entries,
            entry => entry.Level == LogLevel.Error && Equals(operation, entry.Values.GetValueOrDefault("Operation")));

    private static string TitleOf(string code) => code switch
    {
        "patron_types.invalid_name" => "Invalid name",
        "patron_types.invalid_book_limit" => "Invalid book limit",
        "patron_types.invalid_enrolment_fee" => "Invalid enrolment fee",
        "patron_types.invalid_membership_months" => "Invalid membership length",
        "patron_types.invalid_loan_days" => "Invalid loan days",
        "patron_types.invalid_renewals" => "Invalid renewals",
        "patron_types.invalid_renewal_days" => "Invalid renewal days",
        "patron_types.invalid_fine_per_day" => "Invalid fine per day",
        "patron_types.invalid_reservations" => "Invalid reservations",
        "patron_types.invalid_pickup_days" => "Invalid pickup days",
        "patron_types.invalid_deposit" => "Invalid deposit",
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, null),
    };

    private static string DetailOf(string code) => code switch
    {
        "patron_types.invalid_name" => "The name must have from 1 to 50 characters.",
        "patron_types.invalid_book_limit" => "The book limit must be a whole number from 1 to 99.",
        "patron_types.invalid_enrolment_fee" => "The enrolment fee must be an amount from 0 to 9999.99, with at most two decimal places.",
        "patron_types.invalid_membership_months" => "The membership length must be 1 month or 1 year.",
        "patron_types.invalid_loan_days" => "The loan days must be a whole number from 1 to 365.",
        "patron_types.invalid_renewals" => "The renewals must be a whole number from 0 to 99.",
        "patron_types.invalid_renewal_days" => "The renewal days must be a whole number from 1 to 365.",
        "patron_types.invalid_fine_per_day" => "The fine per day must be an amount from 0 to 999.99, with at most two decimal places.",
        "patron_types.invalid_reservations" => "The reservations must be a whole number from 0 to 99.",
        "patron_types.invalid_pickup_days" => "The pickup days must be a whole number from 1 to 99.",
        "patron_types.invalid_deposit" => "The deposit must be a whole amount from 0 to 99999.",
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, null),
    };

    private static ApiTestHostFactory HostWith(FakePatronTypeGateways koha) =>
        new(services =>
        {
            services.RemoveAll<IListPatronCategoriesGateway>();
            services.RemoveAll<IListPatronTypeLimitsGateway>();
            services.RemoveAll<IAddPatronCategoryGateway>();
            services.RemoveAll<ISetPatronTypeLimitsGateway>();
            services.AddSingleton<IListPatronCategoriesGateway>(koha);
            services.AddSingleton<IListPatronTypeLimitsGateway>(koha);
            services.AddSingleton<IAddPatronCategoryGateway>(koha);
            services.AddSingleton<ISetPatronTypeLimitsGateway>(koha);
            services.RemoveAll<LibraryCalendar>();
            services.AddSingleton(PatronCalendars.December12);
        });

    private static JsonObject JsonBody(string json) => JsonNode.Parse(json)!.AsObject();

    private static Task<HttpResponseMessage> PostAsync(ApiTestHostFactory factory, JsonObject body) =>
        factory.CreateStaffClient().PostAsync(
            PatronTypesRoute,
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
