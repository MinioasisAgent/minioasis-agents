using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Minioasis.Api.Tests.Patrons.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.UseCases;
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
    public async Task Behavior_004_01_and_rule_051_3_returns_each_patron_type_with_its_limits_its_two_fine_caps_and_its_two_price_limits()
    {
        var koha = new FakePatronTypeGateways
        {
            Categories =
            [
                new PatronCategory("GOLD", "Gold", 30m, IsStaff: false, MembershipMonths: 12, Deposit: 50),
                new PatronCategory("FREE", "Free patron", 0m, IsStaff: false),
                new PatronCategory("READ", "Reader", 0m, IsStaff: false, MembershipMonths: 12, Deposit: 50),
                new PatronCategory("STAFF", "Staff", 0m, IsStaff: true),
            ],
            Rules =
            [
                new PatronTypeRuleEntry("GOLD", new StoredPatronTypeLimits(3, 21, 2, 14, 0.5m, 5, 3, FineCap: 20m, FineStopsAtPrice: true)),
                new PatronTypeRuleEntry("READ", new StoredPatronTypeLimits(0, 21, 2, 14, 0.5m, 0, 3, FineCap: 20m)),
            ],
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync(PatronTypesRoute, Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertJson(
            """
            [
              {"id":"FREE","name":"Free patron","enrolmentFee":0,"membershipMonths":null,"newMembershipEnd":null,"bookLimit":null,"loanDays":null,"renewals":null,"renewalDays":null,"finePerDay":null,"fineCap":null,"fineCapToSet":null,"fineStopsAtPrice":false,"fineStopsAtPriceToSet":true,"reservationsAllowed":null,"pickupDays":null,"deposit":null},
              {"id":"GOLD","name":"Gold","enrolmentFee":30,"membershipMonths":12,"newMembershipEnd":"2027-12-11","bookLimit":3,"loanDays":21,"renewals":2,"renewalDays":14,"finePerDay":0.5,"fineCap":20,"fineCapToSet":16.67,"fineStopsAtPrice":true,"fineStopsAtPriceToSet":false,"reservationsAllowed":5,"pickupDays":3,"deposit":50},
              {"id":"READ","name":"Reader","enrolmentFee":0,"membershipMonths":12,"newMembershipEnd":"2027-12-11","bookLimit":0,"loanDays":21,"renewals":2,"renewalDays":14,"finePerDay":0.5,"fineCap":20,"fineCapToSet":null,"fineStopsAtPrice":false,"fineStopsAtPriceToSet":true,"reservationsAllowed":0,"pickupDays":3,"deposit":50}
            ]
            """,
            await response.Content.ReadAsStringAsync(Cancellation));
        Assert.Equal(["categories", "rules"], koha.Calls);
    }

    // ---- Add ----

    [Fact]
    public async Task Behavior_004_04_and_rule_051_2_returns_201_with_the_new_patron_type_from_the_values_of_the_request()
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
            """{"id":"3BOOKPATRO","name":"3-book patron","enrolmentFee":10.5,"membershipMonths":12,"newMembershipEnd":"2027-12-11","bookLimit":3,"loanDays":21,"renewals":2,"renewalDays":14,"finePerDay":0.5,"fineCap":16.67,"fineCapToSet":16.67,"fineStopsAtPrice":false,"fineStopsAtPriceToSet":false,"reservationsAllowed":5,"pickupDays":3,"deposit":50}""",
            await response.Content.ReadAsStringAsync(Cancellation));
        Assert.Equal(["categories", "create 3BOOKPATRO", "set 3BOOKPATRO"], koha.Calls);
        Assert.Equal(50, koha.CreatedType!.Deposit);
        Assert.Equal(16.67m, koha.SetFineCap);
        Assert.False(koha.SetFineStopsAtPrice);
    }

    [Fact]
    public async Task Rule_051_1_and_2_the_add_with_a_book_limit_of_0_has_no_fine_cap_and_stops_fines_at_the_price()
    {
        var koha = new FakePatronTypeGateways();
        await using var factory = HostWith(koha);
        var body = ValidAddBody();
        body["bookLimit"] = 0;

        using var response = await PostAsync(factory, body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var answer = JsonNode.Parse(await response.Content.ReadAsStringAsync(Cancellation))!;
        Assert.Equal(0, (int)answer["bookLimit"]!);
        Assert.Null(answer["fineCap"]);
        Assert.Null(answer["fineCapToSet"]);
        Assert.True((bool)answer["fineStopsAtPrice"]!);
        Assert.True((bool)answer["fineStopsAtPriceToSet"]!);
        Assert.Equal(0, koha.SetLimits!.BookLimit);
        Assert.Null(koha.SetFineCap);
        Assert.True(koha.SetFineStopsAtPrice);
    }

    [Fact]
    public async Task Behavior_004_05_and_023_10_the_add_sends_and_answers_loan_days_renewal_days_and_pickup_days_of_0()
    {
        var koha = new FakePatronTypeGateways();
        await using var factory = HostWith(koha);
        var body = ValidAddBody();
        body["loanDays"] = 0;
        body["renewalDays"] = 0;
        body["pickupDays"] = 0;

        using var response = await PostAsync(factory, body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var answer = JsonNode.Parse(await response.Content.ReadAsStringAsync(Cancellation))!;
        Assert.Equal((0, 0, 0), ((int)answer["loanDays"]!, (int)answer["renewalDays"]!, (int)answer["pickupDays"]!));
        Assert.Equal((0, 0, 0), (koha.SetLimits!.LoanDays, koha.SetLimits.RenewalDays, koha.SetLimits.PickupDays));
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
    public async Task Behavior_004_05_refuses_an_unknown_property()
    {
        var koha = new FakePatronTypeGateways();
        await using var factory = HostWith(koha);
        var body = ValidAddBody();
        body["foo"] = "bar";

        using var response = await PostAsync(factory, body);

        await ProblemAssert.IsInvalidRequestAsync(response);
        Assert.Empty(koha.Calls);
    }

    /// <summary>
    /// For each field of the add, the JSON values that are not valid (behavior 5): missing, <c>null</c>, and the cases
    /// that the behavior names for the kind of field. A value of the wrong JSON type is refused before Application
    /// (JsonRequestBodyTests).
    /// </summary>
    public static TheoryData<string, string?> InvalidAddValues => [.. InvalidValues()];

    private static IEnumerable<(string Property, string? Json)> InvalidValues()
    {
        string?[] names = [null, "null", "\"\"", "\"   \"", $"\"{new string('a', 51)}\""];
        foreach (var name in names)
        {
            yield return ("name", name);
        }

        foreach (var (property, minimum, maximum) in WholeNumbers)
        {
            string?[] values = [null, "null", "1.5", Invariant($"{minimum - 1}"), Invariant($"{maximum + 1}")];
            foreach (var value in values)
            {
                yield return (property, value);
            }
        }

        // Rule 7 of brief 028: 1 and 12 are the only valid membership lengths.
        string?[] months = [null, "null", "1.5", "0", "2", "6", "11", "13", "24", "120"];
        foreach (var value in months)
        {
            yield return ("membershipMonths", value);
        }

        foreach (var (property, maximum) in Amounts)
        {
            string?[] values = [null, "null", "-0.01", "1.005", Invariant($"{maximum + 0.01m}")];
            foreach (var value in values)
            {
                yield return (property, value);
            }
        }
    }

    private static readonly (string Property, int Minimum, int Maximum)[] WholeNumbers =
    [
        ("bookLimit", 0, 99),
        ("loanDays", 0, 365),
        ("renewals", 0, 99),
        ("renewalDays", 0, 365),
        ("reservationsAllowed", 0, 99),
        ("pickupDays", 0, 99),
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
    [MemberData(nameof(ValidAddValues))]
    public async Task Behavior_004_05_accepts_each_valid_value_by_its_exact_value(string property, string json)
    {
        await using var factory = HostWith(new FakePatronTypeGateways());
        var body = ValidAddBody();
        body[property] = JsonNode.Parse(json);

        using var response = await PostAsync(factory, body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Behavior_004_06_names_the_earlier_field_when_two_are_not_valid()
    {
        await using var factory = HostWith(new FakePatronTypeGateways());
        var body = ValidAddBody();
        body["bookLimit"] = 100;
        body["loanDays"] = 366;

        using var response = await PostAsync(factory, body);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "patron_types.invalid_book_limit",
            "Invalid book limit",
            "The book limit must be a whole number from 0 to 99.");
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

    [Fact]
    public async Task Rule_051_2_the_change_sets_the_fine_cap_from_the_deposit_in_koha_and_the_book_limit_of_the_request()
    {
        var koha = new FakePatronTypeGateways
        {
            Categories = [new PatronCategory("GOLD", "Gold", 30m, IsStaff: false, MembershipMonths: 12, Deposit: 60)],
        };
        await using var factory = HostWith(koha);

        using var response = await PutAsync(factory, GoldLimitsRoute, JsonBody("""{"bookLimit":4,"loanDays":7,"renewals":1,"renewalDays":5,"finePerDay":1.25,"reservationsAllowed":0,"pickupDays":99}"""));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(15m, koha.SetFineCap);
        Assert.False(koha.SetFineStopsAtPrice);
    }

    [Fact]
    public async Task Rule_051_1_and_2_the_change_with_a_book_limit_of_0_removes_the_fine_cap_and_stops_fines_at_the_price()
    {
        var koha = new FakePatronTypeGateways
        {
            Categories = [new PatronCategory("GOLD", "Gold", 30m, IsStaff: false, MembershipMonths: 12, Deposit: 60)],
        };
        await using var factory = HostWith(koha);

        using var response = await PutAsync(factory, GoldLimitsRoute, JsonBody("""{"bookLimit":0,"loanDays":7,"renewals":1,"renewalDays":5,"finePerDay":1.25,"reservationsAllowed":0,"pickupDays":99}"""));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(["categories", "rules", "set GOLD"], koha.Calls);
        Assert.Equal(0, koha.SetLimits!.BookLimit);
        Assert.Null(koha.SetFineCap);
        Assert.True(koha.SetFineStopsAtPrice);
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
    [InlineData("bookLimit", "0")]
    [InlineData("loanDays", "2.1e1")]
    [InlineData("loanDays", "0")]
    [InlineData("renewals", "0")]
    [InlineData("renewalDays", "14.0")]
    [InlineData("renewalDays", "0")]
    [InlineData("pickupDays", "0")]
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
        body["bookLimit"] = 100;
        body["loanDays"] = 366;

        using var response = await PutAsync(factory, GoldLimitsRoute, body);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "patron_types.invalid_book_limit",
            "Invalid book limit",
            "The book limit must be a whole number from 0 to 99.");
    }

    [Theory]
    [InlineData("""{"name":"Another","enrolmentFee":5}""")]
    [InlineData("""{"name":5,"enrolmentFee":"abc","membershipMonths":-1,"foo":"bar"}""")]
    public async Task Behavior_004_13_refuses_name_enrolment_fee_and_other_properties_in_a_valid_body(string extra)
    {
        var koha = new FakePatronTypeGateways();
        await using var factory = HostWith(koha);
        var body = ValidLimitsBody();
        foreach (var (name, value) in JsonBody(extra))
        {
            body[name] = value?.DeepClone();
        }

        using var response = await PutAsync(factory, GoldLimitsRoute, body);

        await ProblemAssert.IsInvalidRequestAsync(response);
        Assert.Empty(koha.Calls);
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

    /// <summary>Rule 6 of brief 028: Koha holds 0.50 for GOLD, so a fine of 1.25 is refused and nothing is written.</summary>
    [Fact]
    public async Task Rule_028_6_returns_409_fine_fixed_for_a_different_fine_and_writes_nothing()
    {
        var koha = new FakePatronTypeGateways
        {
            Rules =
                [new PatronTypeRuleEntry("GOLD", new StoredPatronTypeLimits(3, 21, 2, 14, 0.5m, 5, 3))],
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
            Rules =
                [new PatronTypeRuleEntry("GOLD", new StoredPatronTypeLimits(3, 21, 2, 14, 0.5m, 5, 3))],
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
            {"firstName":"Mei Ling","lastName":"Tan","patronTypeId":"FEE","gender":"female","idNumber":"900101-01-1234","mobile":"012-345 6789"}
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
        Assert.Equal("AddPatronTypeUseCase", services.GetRequiredService<AddPatronTypeUseCase>().GetType().Name);
        Assert.Equal("SetPatronTypeLimitsUseCase", services.GetRequiredService<SetPatronTypeLimitsUseCase>().GetType().Name);
        Assert.Equal("ListPatronTypesUseCase", services.GetRequiredService<ListPatronTypesUseCase>().GetType().Name);
    }

    // ---- Helpers ----

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static string Invariant(FormattableString value) => value.ToString(CultureInfo.InvariantCulture);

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
        "patron_types.invalid_book_limit" => "The book limit must be a whole number from 0 to 99.",
        "patron_types.invalid_enrolment_fee" => "The enrolment fee must be an amount from 0 to 9999.99, with at most two decimal places.",
        "patron_types.invalid_membership_months" => "The membership length must be 1 month or 1 year.",
        "patron_types.invalid_loan_days" => "The loan days must be a whole number from 0 to 365.",
        "patron_types.invalid_renewals" => "The renewals must be a whole number from 0 to 99.",
        "patron_types.invalid_renewal_days" => "The renewal days must be a whole number from 0 to 365.",
        "patron_types.invalid_fine_per_day" => "The fine per day must be an amount from 0 to 999.99, with at most two decimal places.",
        "patron_types.invalid_reservations" => "The reservations must be a whole number from 0 to 99.",
        "patron_types.invalid_pickup_days" => "The pickup days must be a whole number from 0 to 99.",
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
