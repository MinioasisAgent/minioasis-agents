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
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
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
        ("ic", "patrons.invalid_ic", true),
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
        ["ic"] = "900101-01-1234",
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
            ["cardNumber", "deposit", "enrolmentFee", "enrolmentFeePayment", "firstName", "id", "lastName"],
            body.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.Equal("42", body.GetProperty("id").GetString());
        Assert.Equal("1043", body.GetProperty("cardNumber").GetString());
        Assert.Equal("Mei Ling", body.GetProperty("firstName").GetString());
        Assert.Equal("Tan", body.GetProperty("lastName").GetString());
        Assert.Equal(JsonValueKind.Number, body.GetProperty("enrolmentFee").ValueKind);
        Assert.Equal(0m, body.GetProperty("enrolmentFee").GetDecimal());
        Assert.Equal("none", body.GetProperty("enrolmentFeePayment").GetString());
        Assert.Equal(JsonValueKind.Number, body.GetProperty("deposit").ValueKind);

        var patron = koha.LastNewPatron!;
        Assert.Equal("Mei Ling", patron.Details.FirstName);
        Assert.Equal("Tan", patron.Details.LastName);
        Assert.Equal("陈美玲", patron.Details.ChineseName);
        Assert.Equal("M3", patron.PatronTypeId);
        Assert.Equal(PatronGender.Female, patron.Details.Gender);
        Assert.Equal("900101011234", patron.Details.Ic);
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
    /// Brief 028, part 3: the request has no dates and no group. When a client still sends them, they are ignored, like
    /// any property that NewPatron does not name.
    /// </summary>
    [Fact]
    public async Task Rule_028_1_ignores_dates_and_a_group_in_the_request()
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);
        var request = ValidBody();
        request["dateEnrolled"] = "2020-01-01";
        request["expiryDate"] = "not a date";
        request["groupId"] = 5;

        using var response = await PostAsync(factory, request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(new DateOnly(2026, 12, 12), koha.LastMembership!.DateEnrolled);
    }

    [Fact]
    public async Task Rule_028_2_returns_400_unusable_membership_length_and_creates_nothing()
    {
        var koha = new FakePatronGateways
        {
            Categories = ListGatewayResult<PatronCategory>.Listed([new PatronCategory("M3", "Patron 3", 0m, IsStaff: false, MembershipMonths: 6)]),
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
    [InlineData(EnrolmentFeePayment.Recorded, "recorded")]
    [InlineData(EnrolmentFeePayment.NotConfirmed, "not_confirmed")]
    public async Task Behavior_003_25_returns_the_fee_of_the_patron_type_and_the_state_of_its_payment(
        EnrolmentFeePayment payment,
        string expected)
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
        Assert.Equal(30m, koha.LastPaymentAmount);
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
    public async Task Behavior_003_04_ignores_an_unknown_property()
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);
        var request = ValidBody();
        request["foo"] = new JsonArray(1, 2);

        using var response = await PostAsync(factory, request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    public static TheoryData<string, string?, string?> MalformedBodies => new()
    {
        { "no body", null, null },
        { "empty body", "", "application/json" },
        { "array", "[]", "application/json" },
        { "null", "null", "application/json" },
        { "string", "\"patron\"", "application/json" },
        { "number", "5", "application/json" },
        { "not JSON", "firstName=Mei", "application/json" },
        { "truncated JSON", """{"firstName":"Mei""", "application/json" },
        { "text/plain", ValidBody().ToJsonString(), "text/plain" },
        { "no content type", ValidBody().ToJsonString(), null },
        { "form", ValidBody().ToJsonString(), "application/x-www-form-urlencoded" },
        { "problem+json", ValidBody().ToJsonString(), "application/problem+json" },
    };

    [Theory]
    [MemberData(nameof(MalformedBodies))]
    public async Task Behavior_003_04_returns_400_invalid_request_for_a_body_that_is_not_a_json_object(
        string name,
        string? body,
        string? contentType)
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);
        using var content = body is null ? null : new ByteArrayContent(Encoding.UTF8.GetBytes(body));
        if (content is not null && contentType is not null)
        {
            content.Headers.TryAddWithoutValidation("Content-Type", contentType);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, PatronsRoute) { Content = content };

        using var response = await factory.CreateStaffClient().SendAsync(request, TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "patrons.invalid_request",
            "Invalid request",
            "The request must be a JSON object.");
        Assert.True(koha.Calls == 0, name);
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

    public static TheoryData<string, string, string> WrongTypes
    {
        get
        {
            var data = new TheoryData<string, string, string>();
            foreach (var entry in Fields)
            {
                foreach (var value in new[] { "5", "true", "{}", "[\"Tan\"]" })
                {
                    data.Add(entry.Property, value, entry.Code);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(WrongTypes))]
    public async Task Behavior_003_04_returns_400_with_the_code_of_a_field_of_the_wrong_json_type(
        string property,
        string value,
        string code)
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);
        var request = ValidBody();
        request[property] = JsonNode.Parse(value);

        using var response = await PostAsync(factory, request);

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, code, TitleOf(code), DetailOf(code));
        Assert.Equal(0, koha.Calls);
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

    /// <summary>
    /// A JSON string with an unpaired surrogate escape, such as a browser writes for a broken emoji, is valid JSON
    /// but cannot be read as a .NET string. The escape stands in the JSON text as written.
    /// </summary>
    [Theory]
    [InlineData("\\ud800", null, "patrons.invalid_first_name", "firstName")]
    [InlineData("Gold\\ud83d", null, "patrons.invalid_note", "note")]
    [InlineData("\\udc00", null, "patrons.invalid_email", "email", "note")]
    [InlineData("\\ud800", "gender", "patrons.invalid_chinese_name", "chineseName")]
    public async Task Behavior_003_04_returns_400_with_the_code_of_the_first_field_whose_string_has_an_unpaired_surrogate(
        string escaped,
        string? laterInvalidField,
        string code,
        params string[] properties)
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);
        var request = ValidBody();
        foreach (var property in properties)
        {
            request[property] = "__UNPAIRED__";
        }

        if (laterInvalidField is not null)
        {
            // A later field is not valid for another reason: the earlier field is still the one named.
            request[laterInvalidField] = "x";
        }

        var json = request.ToJsonString().Replace("\"__UNPAIRED__\"", $"\"{escaped}\"", StringComparison.Ordinal);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        using var response = await factory.CreateStaffClient().PostAsync(PatronsRoute, content, TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, code, TitleOf(code), DetailOf(code));
        Assert.Equal(0, koha.Calls);
    }

    /// <summary>
    /// Bytes that are not valid UTF-8 inside a JSON string are treated like an unpaired surrogate escape: the body is
    /// parsed, and the field is not valid. The bytes <c>ED A0 80</c> encode the surrogate U+D800, which UTF-8 forbids.
    /// </summary>
    [Fact]
    public async Task Behavior_003_04_returns_400_with_the_code_of_a_field_whose_string_has_bytes_that_are_not_valid_utf8()
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);
        var request = ValidBody();
        request["firstName"] = "Mei__BAD__Ling";
        var parts = request.ToJsonString().Split("__BAD__");
        byte[] body = [.. Encoding.UTF8.GetBytes(parts[0]), 0xED, 0xA0, 0x80, .. Encoding.UTF8.GetBytes(parts[1])];
        using var content = new ByteArrayContent(body);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

        using var response = await factory.CreateStaffClient().PostAsync(PatronsRoute, content, TestContext.Current.CancellationToken);

        const string code = "patrons.invalid_first_name";
        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, code, TitleOf(code), DetailOf(code));
        Assert.Equal(0, koha.Calls);
    }

    /// <summary>
    /// A property that the contract does not name is ignored, also when its name holds an unpaired surrogate escape
    /// and so cannot be read as text.
    /// </summary>
    [Theory]
    [InlineData("\\ud800")]
    [InlineData("first\\ud800Name")]
    [InlineData("note\\udc00")]
    public async Task Behavior_003_04_ignores_an_unknown_property_whose_name_has_an_unpaired_surrogate(string escapedName)
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);
        var request = ValidBody();
        request["__NAME__"] = "x";
        var json = request.ToJsonString().Replace("\"__NAME__\"", $"\"{escapedName}\"", StringComparison.Ordinal);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        using var response = await factory.CreateStaffClient().PostAsync(PatronsRoute, content, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("Mei Ling", koha.LastNewPatron!.Details.FirstName);
    }

    /// <summary>A contract name written with a valid escape, here <c>first\u004eame</c>, is still that name.</summary>
    [Fact]
    public async Task Behavior_003_04_reads_a_contract_name_that_is_written_with_a_valid_escape()
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);
        var json = ValidBody().ToJsonString()
            .Replace("\"firstName\"", "\"first\\u004eame\"", StringComparison.Ordinal);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        using var response = await factory.CreateStaffClient().PostAsync(PatronsRoute, content, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("Mei Ling", koha.LastNewPatron!.Details.FirstName);
    }

    /// <summary>When a property occurs twice, the last one counts, as with System.Text.Json's deserializer.</summary>
    [Fact]
    public async Task Behavior_003_04_reads_the_last_of_two_properties_with_the_same_name()
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);
        var json = """{"firstName":"Ah Kow",""" + ValidBody().ToJsonString()[1..];
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        using var response = await factory.CreateStaffClient().PostAsync(PatronsRoute, content, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("Mei Ling", koha.LastNewPatron!.Details.FirstName);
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

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "patrons.invalid_first_name",
            "Invalid first name",
            "The first name must have from 1 to 255 characters.");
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
    public async Task Behavior_003_17_returns_409_in_the_one_error_shape_when_the_ic_is_already_registered()
    {
        await using var factory = HostWith(new FakePatronGateways
        {
            Added = AddPatronGatewayResult.Failed(AddPatronOutcome.IcAlreadyRegistered),
        });

        using var response = await PostAsync(factory, ValidBody());

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.Conflict,
            "patrons.ic_already_registered",
            "IC already registered",
            "Another patron already has this IC.");
        Assert.DoesNotContain(factory.Logs.Entries, entry => entry.Level >= LogLevel.Error);
    }

    [Theory]
    [InlineData(AddPatronOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(AddPatronOutcome.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData(AddPatronOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Masks_each_koha_failure_of_the_create_with_its_status_and_logs_the_operation(
        AddPatronOutcome outcome,
        HttpStatusCode status)
    {
        await using var factory = HostWith(new FakePatronGateways { Added = AddPatronGatewayResult.Failed(outcome) });

        using var response = await PostAsync(factory, ValidBody());

        await ProblemAssert.IsMaskedAsync(response, status);
        Assert.Contains(factory.Logs.Entries, entry => entry.Level == LogLevel.Error && entry.Message.Contains("patrons.add", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(ListOutcome.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData(ListOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Behavior_003_12_masks_a_failure_of_the_patron_types_during_a_create(ListOutcome outcome, HttpStatusCode status)
    {
        var koha = new FakePatronGateways { Categories = ListGatewayResult<PatronCategory>.Failed(outcome) };
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, ValidBody());

        await ProblemAssert.IsMaskedAsync(response, status);
        Assert.Null(koha.LastNewPatron);
    }

    [Fact]
    public async Task Behavior_003_21_returns_200_with_each_field_of_the_record_and_the_route_value_reaches_the_gateway()
    {
        var koha = new FakePatronGateways
        {
            Patron = GetPatronGatewayResult.Found(new GetPatronResponse(
                "42", "1043", "Mei Ling", "Tan", "陈美玲", "2026-12-04", "2027-12-04", "M3", PatronGender.Female,
                "900101011234", "012-345 6789", "meiling@example.com", "12 Jalan Example", "Taman Example", "Kuala Lumpur",
                "Wilayah Persekutuan", "50000", "Malaysia", "Prefers a phone call.", Expired: false,
                LastModified: new DateTimeOffset(2026, 12, 12, 9, 41, 27, TimeSpan.FromHours(8)))),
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
                  "gender": "female", "ic": "900101011234", "mobile": "012-345 6789", "email": "meiling@example.com",
                  "addressLine1": "12 Jalan Example", "addressLine2": "Taman Example", "city": "Kuala Lumpur",
                  "state": "Wilayah Persekutuan", "postcode": "50000", "country": "Malaysia", "note": "Prefers a phone call.",
                  "expired": false, "nextPatronTypeId": null, "nextPatronTypeFrom": null,
                  "status": { "state": "active", "suspendedBecause": null, "owed": 0, "deposit": 0, "lateFinesSoFar": 0, "terminatedOn": null, "terminationReason": null },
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
            Patron = GetPatronGatewayResult.Found(new GetPatronResponse(
                "42", null, null, "Tan", null, null, "2027-06-29", "M3", null, null, null, null, null, null, null, null, null, null, null,
                Expired: false, NextPatronTypeId: "M5", NextPatronTypeFrom: new DateOnly(2027, 6, 30))),
        });

        using var response = await factory.CreateStaffClient().GetAsync($"{PatronsRoute}/42", TestContext.Current.CancellationToken);

        var body = await ReadJsonAsync(response);
        Assert.Equal(("M5", "2027-06-30"), (body.GetProperty("nextPatronTypeId").GetString(), body.GetProperty("nextPatronTypeFrom").GetString()));
    }

    [Fact]
    public async Task Rule_030_2_the_record_of_a_terminated_patron_names_the_date_and_the_reason()
    {
        await using var factory = HostWith(new FakePatronGateways
        {
            Patron = GetPatronGatewayResult.Found(new GetPatronResponse(
                "42", null, null, "Tan", null, null, "2027-06-29", "M3", null, null, null, null, null, null, null, null, null, null, null,
                Expired: false, Termination: new PatronTermination(new DateOnly(2027, 2, 1), TerminationReason.DepositWithdrawn))),
        });

        using var response = await factory.CreateStaffClient().GetAsync($"{PatronsRoute}/42", TestContext.Current.CancellationToken);

        var status = (await ReadJsonAsync(response)).GetProperty("status");
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""{ "state": "terminated", "suspendedBecause": null, "owed": 0, "deposit": 0, "lateFinesSoFar": 0, "terminatedOn": "2027-02-01", "terminationReason": "deposit_withdrawn" }"""),
            JsonNode.Parse(status.GetRawText())), status.GetRawText());
    }

    [Fact]
    public async Task Rule_030_2_the_record_of_a_patron_who_owes_the_deposit_names_the_amounts()
    {
        var koha = new FakePatronGateways
        {
            Categories = ListGatewayResult<PatronCategory>.Listed([new PatronCategory("M3", "Patron 3", 0m, IsStaff: false, MembershipMonths: 12, Deposit: 50)]),
            Patron = GetPatronGatewayResult.Found(new GetPatronResponse(
                "42", null, null, "Tan", null, null, "2027-06-29", "M3", null, null, null, null, null, null, null, null, null, null, null,
                Expired: false)),
        };
        await using var factory = HostWith(koha, new FakeStandingGateways { Balance = 60.004m });

        using var response = await factory.CreateStaffClient().GetAsync($"{PatronsRoute}/42", TestContext.Current.CancellationToken);

        var status = (await ReadJsonAsync(response)).GetProperty("status");
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""{ "state": "suspended", "suspendedBecause": "owes", "owed": 60, "deposit": 50, "lateFinesSoFar": 0, "terminatedOn": null, "terminationReason": null }"""),
            JsonNode.Parse(status.GetRawText())), status.GetRawText());
    }

    [Fact]
    public async Task Rule_036_2_the_record_of_a_patron_whose_late_books_reach_the_deposit_names_the_fine_so_far()
    {
        var koha = new FakePatronGateways
        {
            Categories = ListGatewayResult<PatronCategory>.Listed([new PatronCategory("M3", "Patron 3", 0m, IsStaff: false, MembershipMonths: 12, Deposit: 50)]),
            Patron = GetPatronGatewayResult.Found(new GetPatronResponse(
                "42", null, null, "Tan", null, null, "2027-06-29", "M3", null, null, null, null, null, null, null, null, null, null, null,
                Expired: false)),
        };
        var standing = new FakeStandingGateways { Balance = 40m, FinePerDay = 1m, Loans = [FakeStandingGateways.LateLoan(10)] };
        await using var factory = HostWith(koha, standing);

        using var response = await factory.CreateStaffClient().GetAsync($"{PatronsRoute}/42", TestContext.Current.CancellationToken);

        var status = (await ReadJsonAsync(response)).GetProperty("status");
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""{ "state": "suspended", "suspendedBecause": "late_books", "owed": 40, "deposit": 50, "lateFinesSoFar": 10, "terminatedOn": null, "terminationReason": null }"""),
            JsonNode.Parse(status.GetRawText())), status.GetRawText());
    }

    [Theory]
    [InlineData(PatronGender.Male, "male")]
    [InlineData(null, null)]
    public async Task Behavior_003_22_returns_null_for_each_field_that_the_record_lacks(PatronGender? gender, string? expected)
    {
        await using var factory = HostWith(new FakePatronGateways
        {
            Patron = GetPatronGatewayResult.Found(new GetPatronResponse(
                "42", null, null, "Tan", null, null, null, null, gender, null, null, null, null, null, null, null, null, null, null,
                Expired: false)),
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
            Patron = GetPatronGatewayResult.Found(new GetPatronResponse(
                "42", null, null, "Tan", null, null, expiryDate, null, null, null, null, null, null, null, null, null,
                null, null, null, Expired: expired)),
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

    [Theory]
    [InlineData(GetPatronOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(GetPatronOutcome.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData(GetPatronOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Behavior_003_24_masks_each_koha_failure_of_the_read_and_logs_the_operation(
        GetPatronOutcome outcome,
        HttpStatusCode status)
    {
        await using var factory = HostWith(new FakePatronGateways { Patron = GetPatronGatewayResult.Failed(outcome) });

        using var response = await factory.CreateStaffClient().GetAsync($"{PatronsRoute}/42", TestContext.Current.CancellationToken);

        await ProblemAssert.IsMaskedAsync(response, status);
        Assert.Contains(factory.Logs.Entries, entry => entry.Level == LogLevel.Error && entry.Message.Contains("patrons.get", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Behavior_003_13_returns_the_patron_types_without_staff_ordered_and_with_the_values_of_brief_004_null()
    {
        await using var factory = HostWith(new FakePatronGateways
        {
            Categories = ListGatewayResult<PatronCategory>.Listed(
            [
                new PatronCategory("B", "adult", 12.5m, IsStaff: false),
                new PatronCategory("C", "Zebra", 0m, IsStaff: false),
                new PatronCategory("S", "Staff", 0m, IsStaff: true),
                new PatronCategory("A", "Adult", 30m, IsStaff: false),
                new PatronCategory("D", null, 0m, IsStaff: false),
            ]),
        });

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/patron-types", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = await ReadJsonAsync(response);
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""
                    [
                      {"id":"A","name":"Adult","enrolmentFee":30,"membershipMonths":null,"bookLimit":null,"loanDays":null,"renewals":null,"renewalDays":null,"finePerDay":null,"reservationsAllowed":null,"pickupDays":null,"newMembershipEnd":null,"deposit":null},
                      {"id":"B","name":"adult","enrolmentFee":12.5,"membershipMonths":null,"bookLimit":null,"loanDays":null,"renewals":null,"renewalDays":null,"finePerDay":null,"reservationsAllowed":null,"pickupDays":null,"newMembershipEnd":null,"deposit":null},
                      {"id":"D","name":"D","enrolmentFee":0,"membershipMonths":null,"bookLimit":null,"loanDays":null,"renewals":null,"renewalDays":null,"finePerDay":null,"reservationsAllowed":null,"pickupDays":null,"newMembershipEnd":null,"deposit":null},
                      {"id":"C","name":"Zebra","enrolmentFee":0,"membershipMonths":null,"bookLimit":null,"loanDays":null,"renewals":null,"renewalDays":null,"finePerDay":null,"reservationsAllowed":null,"pickupDays":null,"newMembershipEnd":null,"deposit":null}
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
            Categories = ListGatewayResult<PatronCategory>.Listed([new PatronCategory("S", "Staff", 0m, IsStaff: true)]),
        });

        using var response = await factory.CreateStaffClient().GetAsync(route, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("[]", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("/api/v1/patron-types", "patrons.list_types", ListOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData("/api/v1/patron-types", "patrons.list_types", ListOutcome.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData("/api/v1/patron-types", "patrons.list_types", ListOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Behavior_003_15_masks_each_koha_failure_of_a_list_and_logs_the_operation(
        string route,
        string operation,
        ListOutcome outcome,
        HttpStatusCode status)
    {
        await using var factory = HostWith(new FakePatronGateways
        {
            Categories = ListGatewayResult<PatronCategory>.Failed(outcome),
        });

        using var response = await factory.CreateStaffClient().GetAsync(route, TestContext.Current.CancellationToken);

        await ProblemAssert.IsMaskedAsync(response, status);
        Assert.Contains(factory.Logs.Entries, entry => entry.Level == LogLevel.Error && entry.Message.Contains(operation, StringComparison.Ordinal));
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
        var record = GetPatronGatewayResult.Found(new GetPatronResponse(
            "42", cardNumber, "Zqx18FirstName", "Zqx18LastName", "Zqx18陈美玲", "1987-03-29", "2093-11-17", "M3", PatronGender.Female, "ZQX18IC907315", "Zqx18 Mobile 6127", "zqx18.email@zqx18.example",
            "Zqx18 Address One", "Zqx18 Address Two", "Zqx18City", "Zqx18State", "Zqx18Postcode", "Zqx18Country",
            "Zqx18 Note", Expired: false));
        var added = AddPatronGatewayResult.Added(
            new AddedPatron(FakePatronGateways.Id(42), cardNumber, "Zqx18FirstName", "Zqx18LastName"));
        var hosts = new[]
        {
            new FakePatronGateways { Patron = record, Added = added },
            new FakePatronGateways { Added = AddPatronGatewayResult.Failed(AddPatronOutcome.IcAlreadyRegistered) },
            new FakePatronGateways { Added = AddPatronGatewayResult.Failed(AddPatronOutcome.InvalidResponse) },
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

    private static string TitleOf(string code) => code switch
    {
        "patrons.invalid_first_name" => "Invalid first name",
        "patrons.invalid_last_name" => "Invalid last name",
        "patrons.invalid_chinese_name" => "Invalid Chinese name",
        "patrons.invalid_patron_type" => "Invalid patron type",
        "patrons.invalid_gender" => "Invalid gender",
        "patrons.invalid_ic" => "Invalid IC",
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
        "patrons.invalid_ic" => "The IC must have from 1 to 32 letters and digits.",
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
