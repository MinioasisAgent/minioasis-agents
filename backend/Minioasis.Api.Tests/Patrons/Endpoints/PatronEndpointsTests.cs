using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Minioasis.Api.Tests.Patrons.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Errors;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Api.Tests.Patrons.Endpoints;

public sealed class PatronEndpointsTests
{
    private const string PatronsRoute = "/api/v1/patrons";

    /// <summary>Each property of NewPatron with the code of its row in brief 003, part 3, in the order of the table.</summary>
    private static readonly (string Property, string Code, bool Required)[] Fields =
    [
        ("firstName", "patrons.invalid_first_name", true),
        ("lastName", "patrons.invalid_last_name", true),
        ("chineseName", "patrons.invalid_chinese_name", false),
        ("patronTypeId", "patrons.invalid_patron_type", true),
        ("gender", "patrons.invalid_gender", true),
        ("idNumber", "patrons.invalid_id_number", true),
        ("mobile", "patrons.invalid_mobile", true),
        ("email", "patrons.invalid_email", false),
        ("addressLine1", "patrons.invalid_address", false),
        ("addressLine2", "patrons.invalid_address", false),
        ("city", "patrons.invalid_address", false),
        ("state", "patrons.invalid_address", false),
        ("postcode", "patrons.invalid_address", false),
        ("country", "patrons.invalid_address", false),
        ("note", "patrons.invalid_note", false),
    ];

    private static JsonObject ValidBody() => new()
    {
        ["firstName"] = "Mei Ling",
        ["lastName"] = "Tan",
        ["chineseName"] = "陈美玲",
        ["patronTypeId"] = "M3",
        ["gender"] = "female",
        ["idNumber"] = "900101-01-1234",
        ["mobile"] = "012-345 6789",
        ["email"] = "meiling@example.com",
        ["addressLine1"] = "12 Jalan Example",
        ["addressLine2"] = "Taman Example",
        ["city"] = "Kuala Lumpur",
        ["state"] = "Wilayah Persekutuan",
        ["postcode"] = "50000",
        ["country"] = "Malaysia",
        ["note"] = "Prefers a phone call.",
    };

    [Fact]
    public async Task Behavior_003_01_returns_201_with_the_new_patron_and_the_body_reaches_the_gateway()
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, ValidBody());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = await ReadJsonAsync(response);
        Assert.Equal(
            ["cardNumber", "deposit", "enrolmentFee", "enrolmentFeePayment", "firstName", "id", "lastName", "stoppedAt"],
            body.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.Equal("42", body.GetProperty("id").GetString());
        Assert.Equal("1043", body.GetProperty("cardNumber").GetString());
        Assert.Equal("Mei Ling", body.GetProperty("firstName").GetString());
        Assert.Equal("Tan", body.GetProperty("lastName").GetString());
        Assert.Equal(JsonValueKind.Number, body.GetProperty("enrolmentFee").ValueKind);
        Assert.Equal(0m, body.GetProperty("enrolmentFee").GetDecimal());
        Assert.Equal("none", body.GetProperty("enrolmentFeePayment").GetString());
        Assert.Equal(JsonValueKind.Number, body.GetProperty("deposit").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("stoppedAt").ValueKind);

        var patron = koha.LastNewPatron!;
        Assert.Equal("Mei Ling", patron.Details.FirstName);
        Assert.Equal("Tan", patron.Details.LastName);
        Assert.Equal("陈美玲", patron.Details.ChineseName);
        Assert.Equal("M3", patron.PatronTypeId);
        Assert.Equal(PatronGender.Female, patron.Details.Gender);
        Assert.Equal("900101011234", patron.Details.IdNumber);
        Assert.Equal("012-345 6789", patron.Details.Mobile);
        Assert.Equal("meiling@example.com", patron.Details.Email);
        Assert.Equal("12 Jalan Example", patron.Details.AddressLine1);
        Assert.Equal("Taman Example", patron.Details.AddressLine2);
        Assert.Equal("Kuala Lumpur", patron.Details.City);
        Assert.Equal("Wilayah Persekutuan", patron.Details.State);
        Assert.Equal("50000", patron.Details.Postcode);
        Assert.Equal("Malaysia", patron.Details.Country);
        Assert.Equal("Prefers a phone call.", patron.Details.Note);

        // Brief 028, rule 1: the dates come from the library's calendar, which this host fixes at 12/12/2026.
        Assert.Equal(new PatronMembership(new DateOnly(2026, 12, 12), new DateOnly(2027, 12, 11)), koha.LastMembership);
    }

    /// <summary>
    /// Brief 028, part 3: the request has no dates and no group. When a client still sends one, the request is refused,
    /// like any property that NewPatron does not name.
    /// </summary>
    [Theory]
    [InlineData("dateEnrolled", "\"2020-01-01\"")]
    [InlineData("expiryDate", "\"2027-01-01\"")]
    [InlineData("groupId", "\"A\"")]
    public async Task Rule_028_1_refuses_a_date_or_a_group_in_the_request(string property, string value)
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);
        var request = ValidBody();
        request[property] = JsonNode.Parse(value);

        using var response = await PostAsync(factory, request);

        await ProblemAssert.IsInvalidRequestAsync(response);
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Rule_028_2_returns_400_unusable_membership_length_and_creates_nothing()
    {
        var koha = new FakePatronGateways
        {
            Categories = [new PatronCategory("M3", "Patron 3", 0m, IsStaff: false, MembershipMonths: 6)],
        };
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, ValidBody());

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "patrons.unusable_membership_length",
            "No usable membership length",
            "This patron type has no usable membership length. Tell the maintainer.");
        Assert.Null(koha.LastNewPatron);
    }

    [Theory]
    [InlineData(EnrolmentFeePayment.Recorded, "recorded", null)]
    [InlineData(EnrolmentFeePayment.NotConfirmed, "not_confirmed", "payment")]
    public async Task Behavior_003_25_returns_the_fee_of_the_patron_type_and_the_state_of_its_payment(
        EnrolmentFeePayment payment,
        string expected,
        string? stoppedAt)
    {
        var koha = new FakePatronGateways { Payment = payment };
        await using var factory = HostWith(koha);
        var request = ValidBody();
        request["patronTypeId"] = "FEE";

        using var response = await PostAsync(factory, request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(30m, body.GetProperty("enrolmentFee").GetDecimal());
        Assert.Equal(expected, body.GetProperty("enrolmentFeePayment").GetString());
        Assert.Equal(stoppedAt, body.GetProperty("stoppedAt").GetString());
        Assert.Equal(30m, koha.LastPaymentAmount);
    }

    [Fact]
    public async Task Brief_060_rule_2_one_payment_covers_the_fee_and_the_deposit()
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);
        var request = ValidBody();
        request["patronTypeId"] = "DEP";

        using var response = await PostAsync(factory, request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(80m, koha.LastPaymentAmount);
        Assert.Equal([7, 8], koha.LastPaidChargeIds);
    }

    [Fact]
    public async Task Brief_060_part_5_a_failed_deposit_charge_still_answers_201_and_names_the_step_deposit()
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha, new FakeStandingGateways { ChargeFailure = KohaFailure.Unavailable() });
        var request = ValidBody();
        request["patronTypeId"] = "DEP";

        using var response = await PostAsync(factory, request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(("not_confirmed", "deposit"), (body.GetProperty("enrolmentFeePayment").GetString(), body.GetProperty("stoppedAt").GetString()));
        Assert.Null(koha.LastPaymentAmount);
    }

    [Fact]
    public async Task Behavior_003_02_returns_201_without_the_optional_fields()
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);
        var request = ValidBody();
        foreach (var entry in Fields.Where(candidate => !candidate.Required))
        {
            request.Remove(entry.Property);
        }

        using var response = await PostAsync(factory, request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Null(koha.LastNewPatron!.Details.Email);
        Assert.Null(koha.LastNewPatron.Details.Note);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"   \"")]
    [InlineData("\"\"")]
    public async Task Behavior_003_04_treats_an_optional_field_that_is_null_or_blank_as_absent(string value)
    {
        foreach (var entry in Fields.Where(candidate => !candidate.Required))
        {
            var koha = new FakePatronGateways();
            await using var factory = HostWith(koha);
            var request = ValidBody();
            request[entry.Property] = JsonNode.Parse(value);

            using var response = await PostAsync(factory, request);

            Assert.True(HttpStatusCode.Created == response.StatusCode, $"{entry.Property} = {value}: {response.StatusCode}");
        }
    }

    [Fact]
    public async Task Behavior_003_04_refuses_an_unknown_property()
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);
        var request = ValidBody();
        request["foo"] = new JsonArray(1, 2);

        using var response = await PostAsync(factory, request);

        await ProblemAssert.IsInvalidRequestAsync(response);
        Assert.Equal(0, koha.Calls);
    }

    [Theory]
    [InlineData("application/json; charset=utf-8")]
    [InlineData("Application/JSON")]
    public async Task Accepts_the_content_type_application_json_with_a_parameter_or_in_other_letter_case(string contentType)
    {
        await using var factory = HostWith(new FakePatronGateways());
        using var content = new ByteArrayContent(Encoding.UTF8.GetBytes(ValidBody().ToJsonString()));
        content.Headers.TryAddWithoutValidation("Content-Type", contentType);

        using var response = await factory.CreateStaffClient().PostAsync(PatronsRoute, content, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    public static TheoryData<string, string?, string> MissingRequiredFields
    {
        get
        {
            var data = new TheoryData<string, string?, string>();
            foreach (var entry in Fields.Where(candidate => candidate.Required))
            {
                data.Add(entry.Property, null, entry.Code);
                data.Add(entry.Property, "null", entry.Code);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(MissingRequiredFields))]
    public async Task Behavior_003_04_returns_400_with_the_code_of_a_required_field_that_is_missing_or_null(
        string property,
        string? value,
        string code)
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);
        var request = ValidBody();
        request.Remove(property);
        if (value is not null)
        {
            request[property] = JsonNode.Parse(value);
        }

        using var response = await PostAsync(factory, request);

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, code, TitleOf(code), DetailOf(code));
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Behavior_003_04_compares_property_names_exactly()
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);
        var request = ValidBody();
        request.Remove("firstName");
        request["FirstName"] = "Mei Ling";

        using var response = await PostAsync(factory, request);

        await ProblemAssert.IsInvalidRequestAsync(response);
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Behavior_003_05_names_the_earlier_field_when_two_are_not_valid()
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);
        var request = ValidBody();
        request["patronTypeId"] = "UNKNOWN";
        request["gender"] = "x";

        using var response = await PostAsync(factory, request);

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, "patrons.invalid_gender", "Invalid gender", "Choose Male or Female.");
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Behavior_003_07_returns_400_for_a_patron_type_that_koha_does_not_list()
    {
        await using var factory = HostWith(new FakePatronGateways());
        var request = ValidBody();
        request["patronTypeId"] = "STAFF";

        using var response = await PostAsync(factory, request);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "patrons.invalid_patron_type",
            "Invalid patron type",
            "Choose a patron type from the list.");
    }

    [Fact]
    public async Task Behavior_003_17_returns_409_in_the_one_error_shape_when_the_id_number_is_already_registered()
    {
        await using var factory = HostWith(new FakePatronGateways
        {
            Added = AddPatronGatewayResult.Failed(AddPatronOutcome.IdNumberAlreadyRegistered),
        });

        using var response = await PostAsync(factory, ValidBody());

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.Conflict,
            "patrons.id_number_already_registered",
            "ID already registered",
            "Another patron already has this ID.");
        Assert.DoesNotContain(factory.Logs.Entries, entry => entry.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task Behavior_003_21_returns_200_with_each_field_of_the_record_and_the_route_value_reaches_the_gateway()
    {
        var koha = new FakePatronGateways
        {
            Patron = new GetPatronResponse(
                "42", "1043", "Mei Ling", "Tan", "陈美玲", "2026-12-04", "2027-12-04", "M3", PatronGender.Female,
                "900101011234", "012-345 6789", "meiling@example.com", "12 Jalan Example", "Taman Example", "Kuala Lumpur",
                "Wilayah Persekutuan", "50000", "Malaysia", "Prefers a phone call.", Expired: false,
                LastModified: new DateTimeOffset(2026, 12, 12, 9, 41, 27, TimeSpan.FromHours(8))),
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync($"{PatronsRoute}/42", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = await ReadJsonAsync(response);
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                {
                  "id": "42", "cardNumber": "1043", "firstName": "Mei Ling", "lastName": "Tan", "chineseName": "陈美玲",
                  "dateEnrolled": "2026-12-04", "expiryDate": "2027-12-04", "patronTypeId": "M3",
                  "gender": "female", "idNumber": "900101011234", "mobile": "012-345 6789", "email": "meiling@example.com",
                  "addressLine1": "12 Jalan Example", "addressLine2": "Taman Example", "city": "Kuala Lumpur",
                  "state": "Wilayah Persekutuan", "postcode": "50000", "country": "Malaysia", "note": "Prefers a phone call.",
                  "expired": false, "nextPatronTypeId": null, "nextPatronTypeFrom": null,
                  "status": { "state": "active", "suspendedBecause": null, "owed": 0, "deposit": 0, "terminatedOn": null, "terminationReason": null, "terminationExplanation": null, "donated": null },
                  "lastModified": "2026-12-12T09:41:27+08:00"
                }
                """),
            JsonNode.Parse(body.GetRawText())));
        Assert.Equal(42, koha.LastPatronId!.Value);
    }

    [Fact]
    public async Task Rule_029_8_the_record_names_a_type_booked_from_a_later_day()
    {
        await using var factory = HostWith(new FakePatronGateways
        {
            Patron = new GetPatronResponse(
                "42", null, null, "Tan", null, null, "2027-06-29", "M3", null, null, null, null, null, null, null, null, null, null, null,
                Expired: false, NextPatronTypeId: "M5", NextPatronTypeFrom: new DateOnly(2027, 6, 30)),
        });

        using var response = await factory.CreateStaffClient().GetAsync($"{PatronsRoute}/42", TestContext.Current.CancellationToken);

        var body = await ReadJsonAsync(response);
        Assert.Equal(("M5", "2027-06-30"), (body.GetProperty("nextPatronTypeId").GetString(), body.GetProperty("nextPatronTypeFrom").GetString()));
    }

    [Theory]
    [InlineData(TerminationReason.DepositWithdrawn, null, null, """ "terminationReason": "deposit_withdrawn", "terminationExplanation": null, "donated": null """)]
    [InlineData(TerminationReason.DepositDonated, null, 37.5, """ "terminationReason": "deposit_donated", "terminationExplanation": null, "donated": 37.5 """)]
    [InlineData(TerminationReason.RulesBroken, "Damaged a book", null, """ "terminationReason": "rules_broken", "terminationExplanation": "Damaged a book", "donated": null """)]
    [InlineData(TerminationReason.RulesBroken, null, null, """ "terminationReason": "rules_broken", "terminationExplanation": null, "donated": null """)]
    public async Task Rule_030_2_the_record_of_a_terminated_patron_names_the_date_the_reason_and_its_detail(
        TerminationReason reason,
        string? explanation,
        double? donated,
        string expected)
    {
        await using var factory = HostWith(new FakePatronGateways
        {
            Patron = new GetPatronResponse(
                "42", null, null, "Tan", null, null, "2027-06-29", "M3", null, null, null, null, null, null, null, null, null, null, null,
                Expired: false,
                Termination: new PatronTermination(new DateOnly(2027, 2, 1), reason, explanation, (decimal?)donated)),
        });

        using var response = await factory.CreateStaffClient().GetAsync($"{PatronsRoute}/42", TestContext.Current.CancellationToken);

        var status = (await ReadJsonAsync(response)).GetProperty("status");
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse($$"""{ "state": "terminated", "suspendedBecause": null, "owed": 0, "deposit": 0, "terminatedOn": "2027-02-01", {{expected}} }"""),
            JsonNode.Parse(status.GetRawText())), status.GetRawText());
    }

    [Fact]
    public async Task Rule_030_2_the_record_of_a_patron_who_owes_the_deposit_names_the_amounts()
    {
        var koha = new FakePatronGateways
        {
            Categories = [new PatronCategory("M3", "Patron 3", 0m, IsStaff: false, MembershipMonths: 12, Deposit: 50)],
            Patron = new GetPatronResponse(
                "42", null, null, "Tan", null, null, "2027-06-29", "M3", null, null, null, null, null, null, null, null, null, null, null,
                Expired: false),
        };
        await using var factory = HostWith(koha, new FakeStandingGateways { Balance = 60.004m });

        using var response = await factory.CreateStaffClient().GetAsync($"{PatronsRoute}/42", TestContext.Current.CancellationToken);

        var status = (await ReadJsonAsync(response)).GetProperty("status");
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""{ "state": "suspended", "suspendedBecause": "owes", "owed": 60, "deposit": 50, "terminatedOn": null, "terminationReason": null, "terminationExplanation": null, "donated": null }"""),
            JsonNode.Parse(status.GetRawText())), status.GetRawText());
    }

    [Theory]
    [InlineData(PatronGender.Male, "male")]
    [InlineData(null, null)]
    public async Task Behavior_003_22_returns_null_for_each_field_that_the_record_lacks(PatronGender? gender, string? expected)
    {
        await using var factory = HostWith(new FakePatronGateways
        {
            Patron = new GetPatronResponse(
                "42", null, null, "Tan", null, null, null, null, gender, null, null, null, null, null, null, null, null, null, null,
                Expired: false),
        });

        using var response = await factory.CreateStaffClient().GetAsync($"{PatronsRoute}/42", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(24, body.EnumerateObject().Count());
        Assert.Equal(expected, body.GetProperty("gender").GetString());
        Assert.All(
            body.EnumerateObject().Where(property => property.Name is not ("id" or "lastName" or "gender" or "expired" or "status")),
            property => Assert.Equal(JsonValueKind.Null, property.Value.ValueKind));
    }

    /// <summary>Brief 017, rule 1: the record's <c>expired</c> is the gateway's value, whatever the expiry date says.</summary>
    [Theory]
    [InlineData("2020-01-01", false)]
    [InlineData("2099-12-31", true)]
    public async Task Rule_017_1_returns_the_expired_value_that_koha_reported(string expiryDate, bool expired)
    {
        await using var factory = HostWith(new FakePatronGateways
        {
            Patron = new GetPatronResponse(
                "42", null, null, "Tan", null, null, expiryDate, null, null, null, null, null, null, null, null, null,
                null, null, null, Expired: expired),
        });

        using var response = await factory.CreateStaffClient().GetAsync($"{PatronsRoute}/42", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(expired, body.GetProperty("expired").GetBoolean());
        Assert.Equal(expiryDate, body.GetProperty("expiryDate").GetString());
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("01")]
    [InlineData("1.0")]
    [InlineData("abc")]
    [InlineData("2147483648")]
    [InlineData("%2042")]
    public async Task Behavior_003_24_returns_400_for_an_invalid_identifier_without_calling_koha(string id)
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync($"{PatronsRoute}/{id}", TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "patrons.invalid_identifier",
            "Invalid patron identifier",
            "The patron identifier must be a valid positive identifier.");
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Behavior_003_23_returns_404_with_the_number_in_the_detail_when_koha_has_no_such_patron()
    {
        await using var factory = HostWith(new FakePatronGateways());

        using var response = await factory.CreateStaffClient().GetAsync($"{PatronsRoute}/2147483647", TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.NotFound,
            "patrons.not_found",
            "Patron not found",
            "No patron was found with identifier 2147483647.");
    }

    [Fact]
    public async Task Behavior_003_13_returns_the_patron_types_without_staff_ordered_and_with_the_values_of_brief_004_null()
    {
        await using var factory = HostWith(new FakePatronGateways
        {
            Categories =
            [
                new PatronCategory("B", "adult", 12.5m, IsStaff: false),
                new PatronCategory("C", "Zebra", 0m, IsStaff: false),
                new PatronCategory("S", "Staff", 0m, IsStaff: true),
                new PatronCategory("A", "Adult", 30m, IsStaff: false),
                new PatronCategory("D", null, 0m, IsStaff: false),
            ],
        });

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/patron-types", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = await ReadJsonAsync(response);
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""
                    [
                      {"id":"A","name":"Adult","enrolmentFee":30,"membershipMonths":null,"bookLimit":null,"loanDays":null,"renewals":null,"renewalDays":null,"finePerDay":null,"fineCap":null,"fineCapToSet":null,"fineStopsAtPrice":false,"fineStopsAtPriceToSet":true,"reservationsAllowed":null,"pickupDays":null,"newMembershipEnd":null,"deposit":null},
                      {"id":"B","name":"adult","enrolmentFee":12.5,"membershipMonths":null,"bookLimit":null,"loanDays":null,"renewals":null,"renewalDays":null,"finePerDay":null,"fineCap":null,"fineCapToSet":null,"fineStopsAtPrice":false,"fineStopsAtPriceToSet":true,"reservationsAllowed":null,"pickupDays":null,"newMembershipEnd":null,"deposit":null},
                      {"id":"D","name":"D","enrolmentFee":0,"membershipMonths":null,"bookLimit":null,"loanDays":null,"renewals":null,"renewalDays":null,"finePerDay":null,"fineCap":null,"fineCapToSet":null,"fineStopsAtPrice":false,"fineStopsAtPriceToSet":true,"reservationsAllowed":null,"pickupDays":null,"newMembershipEnd":null,"deposit":null},
                      {"id":"C","name":"Zebra","enrolmentFee":0,"membershipMonths":null,"bookLimit":null,"loanDays":null,"renewals":null,"renewalDays":null,"finePerDay":null,"fineCap":null,"fineCapToSet":null,"fineStopsAtPrice":false,"fineStopsAtPriceToSet":true,"reservationsAllowed":null,"pickupDays":null,"newMembershipEnd":null,"deposit":null}
                    ]
                    """),
                JsonNode.Parse(body.GetRawText())),
            body.GetRawText());
    }

    [Theory]
    [InlineData("/api/v1/patron-types")]
    public async Task Behavior_003_19_returns_200_with_an_empty_list_when_koha_holds_none(string route)
    {
        await using var factory = HostWith(new FakePatronGateways
        {
            Categories = [new PatronCategory("S", "Staff", 0m, IsStaff: true)],
        });

        using var response = await factory.CreateStaffClient().GetAsync(route, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("[]", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task The_unmodified_host_resolves_the_koha_gateways_and_the_use_cases()
    {
        await using var factory = new ApiTestHostFactory();
        _ = factory.Server;
        using var scope = factory.Services.CreateScope();
        var services = scope.ServiceProvider;

        Assert.Equal("KohaListPatronCategoriesAdapter", services.GetRequiredService<IListPatronCategoriesGateway>().GetType().Name);
        Assert.Equal("KohaAddPatronAdapter", services.GetRequiredService<IAddPatronGateway>().GetType().Name);
        Assert.Equal("KohaGetPatronAdapter", services.GetRequiredService<IGetPatronGateway>().GetType().Name);
        Assert.Equal("KohaSearchPatronsAdapter", services.GetRequiredService<ISearchPatronsGateway>().GetType().Name);
        Assert.Equal("AddPatronUseCase", services.GetRequiredService<AddPatronUseCase>().GetType().Name);
        Assert.Equal("GetPatronUseCase", services.GetRequiredService<GetPatronUseCase>().GetType().Name);
        Assert.Equal("SearchPatronsUseCase", services.GetRequiredService<SearchPatronsUseCase>().GetType().Name);
        Assert.Equal("ListPatronTypesUseCase", services.GetRequiredService<ListPatronTypesUseCase>().GetType().Name);
        Assert.Equal("LibraryCalendar", services.GetRequiredService<LibraryCalendar>().GetType().Name);
    }

    /// <summary>
    /// Every value that the test searches the log for is one that a log line cannot hold by chance: each text holds the
    /// marker <c>Zqx18</c>, the card number is a long digit string, and each date is far from the day the test runs.
    /// A short value such as a card number of a few digits also occurs in an elapsed time that a log line holds.
    /// </summary>
    [Fact]
    public async Task Behavior_003_18_logs_no_value_of_a_request_field_or_of_a_record_on_success_and_failure_paths()
    {
        const string cardNumber = "80417263950318";
        var record = new GetPatronResponse(
            "42", cardNumber, "Zqx18FirstName", "Zqx18LastName", "Zqx18陈美玲", "1987-03-29", "2093-11-17", "M3", PatronGender.Female, "ZQX18IC907315", "Zqx18 Mobile 6127", "zqx18.email@zqx18.example",
            "Zqx18 Address One", "Zqx18 Address Two", "Zqx18City", "Zqx18State", "Zqx18Postcode", "Zqx18Country",
            "Zqx18 Note", Expired: false);
        var added = AddPatronGatewayResult.Added(
            new AddedPatron(FakePatronGateways.Id(42), cardNumber, "Zqx18FirstName", "Zqx18LastName"));
        var hosts = new[]
        {
            new FakePatronGateways { Patron = record, Added = added },
            new FakePatronGateways { Added = AddPatronGatewayResult.Failed(AddPatronOutcome.IdNumberAlreadyRegistered) },
            new FakePatronGateways { AddFailure = new KohaFailedException(KohaErrorDefinitions.InvalidResponse, "Koha addPatron answered with status 201, but the answer cannot be used.") },
            new FakePatronGateways { Added = added, Payment = EnrolmentFeePayment.NotConfirmed },
        };
        var text = new StringBuilder();
        var statuses = new List<HttpStatusCode>();

        foreach (var koha in hosts)
        {
            await using var factory = HostWith(koha);
            using (var response = await PostAsync(factory, DistinctiveBody()))
            {
                statuses.Add(response.StatusCode);
            }

            var invalid = DistinctiveBody();
            invalid["email"] = "Zqx18 bad@email";
            using (var response = await PostAsync(factory, invalid))
            {
                statuses.Add(response.StatusCode);
            }

            using (var response = await factory.CreateStaffClient().GetAsync($"{PatronsRoute}/42", TestContext.Current.CancellationToken))
            {
                statuses.Add(response.StatusCode);
            }

            text.AppendJoin('\n', factory.Logs.Entries.Select(entry => string.Join('\n', [entry.Message, .. entry.Values.Select(pair => $"{pair.Key}={pair.Value}"), entry.Exception?.ToString()])));
        }

        // The distinctive body passes every check, so the success path and each failure path of Koha are logged.
        Assert.Equal(
            [
                HttpStatusCode.Created, HttpStatusCode.BadRequest, HttpStatusCode.OK,
                HttpStatusCode.Conflict, HttpStatusCode.BadRequest, HttpStatusCode.NotFound,
                HttpStatusCode.BadGateway, HttpStatusCode.BadRequest, HttpStatusCode.NotFound,
                HttpStatusCode.Created, HttpStatusCode.BadRequest, HttpStatusCode.NotFound,
            ],
            statuses);
        string[] values =
        [
            "Zqx18", "陈美玲", "1987-03-29", "2093-11-17", "zqx18-ic-907315", "ZQX18IC907315", "zqx18.email@zqx18.example",
            cardNumber,
        ];
        var logged = text.ToString();
        Assert.All(values, value => Assert.DoesNotContain(value, logged, StringComparison.Ordinal));
    }

    /// <summary>A valid body for the test of behavior 18, whose every searched value a log line cannot hold by chance.</summary>
    private static JsonObject DistinctiveBody() => new()
    {
        ["firstName"] = "Zqx18FirstName",
        ["lastName"] = "Zqx18LastName",
        ["chineseName"] = "Zqx18陈美玲",
        ["patronTypeId"] = "M3",
        ["gender"] = "female",
        ["idNumber"] = "zqx18-ic-907315",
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

    private static string TitleOf(string code) => code switch
    {
        "patrons.invalid_first_name" => "Invalid first name",
        "patrons.invalid_last_name" => "Invalid last name",
        "patrons.invalid_chinese_name" => "Invalid Chinese name",
        "patrons.invalid_patron_type" => "Invalid patron type",
        "patrons.invalid_gender" => "Invalid gender",
        "patrons.invalid_id_number" => "Invalid ID",
        "patrons.invalid_mobile" => "Invalid mobile number",
        "patrons.invalid_email" => "Invalid email",
        "patrons.invalid_address" => "Invalid address",
        "patrons.invalid_note" => "Invalid note",
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, null),
    };

    private static string DetailOf(string code) => code switch
    {
        "patrons.invalid_first_name" => "The first name must have from 1 to 255 characters.",
        "patrons.invalid_last_name" => "The last name must have from 1 to 255 characters.",
        "patrons.invalid_chinese_name" => "The Chinese name must have at most 255 characters.",
        "patrons.invalid_patron_type" => "Choose a patron type from the list.",
        "patrons.invalid_gender" => "Choose Male or Female.",
        "patrons.invalid_id_number" => "The ID must have from 1 to 32 letters and digits.",
        "patrons.invalid_mobile" => "The mobile number must have from 1 to 32 characters.",
        "patrons.invalid_email" => "The email must be a valid email address.",
        "patrons.invalid_address" => "Each part of the address must have at most 255 characters, and the postcode at most 32.",
        "patrons.invalid_note" => "The note must have at most 1000 characters and must not contain < or >.",
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, null),
    };

    private static ApiTestHostFactory HostWith(FakePatronGateways koha, FakeStandingGateways? standing = null) =>
        new(services =>
        {
            services.RemoveAll<IListPatronCategoriesGateway>();
            services.RemoveAll<IAddPatronGateway>();
            services.RemoveAll<IGetPatronGateway>();
            services.RemoveAll<IListPatronTypeLimitsGateway>();
            services.AddSingleton<IListPatronCategoriesGateway>(koha);
            services.AddSingleton<IAddPatronGateway>(koha);
            services.AddSingleton<IGetPatronGateway>(koha);
            services.AddSingleton<IListPatronTypeLimitsGateway>(koha);
            services.RemoveAll<LibraryCalendar>();
            services.AddSingleton(PatronCalendars.December12);
            services.AddStanding(standing ?? new(), categories: false);
        });

    private static Task<HttpResponseMessage> PostAsync(ApiTestHostFactory factory, JsonObject body)
    {
        var content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        return factory.CreateStaffClient().PostAsync(PatronsRoute, content, TestContext.Current.CancellationToken);
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement.Clone();
}
