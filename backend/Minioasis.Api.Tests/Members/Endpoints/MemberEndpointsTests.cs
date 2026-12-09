using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Minioasis.Api.Tests.Members.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Members.Results;
using Minioasis.Application.Members.UseCases;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Api.Tests.Members.Endpoints;

public sealed class MemberEndpointsTests
{
    private const string MembersRoute = "/api/v1/members";

    /// <summary>Each property of NewMember with the code of its row in brief 003, part 3, in the order of the table.</summary>
    private static readonly (string Property, string Code, bool Required)[] Fields =
    [
        ("firstName", "members.invalid_first_name", true),
        ("lastName", "members.invalid_last_name", true),
        ("chineseName", "members.invalid_chinese_name", false),
        ("dateEnrolled", "members.invalid_date_enrolled", true),
        ("expiryDate", "members.invalid_expiry_date", true),
        ("memberTypeId", "members.invalid_member_type", true),
        ("groupId", "members.invalid_group", true),
        ("gender", "members.invalid_gender", true),
        ("ic", "members.invalid_ic", true),
        ("mobile", "members.invalid_mobile", true),
        ("email", "members.invalid_email", false),
        ("addressLine1", "members.invalid_address", false),
        ("addressLine2", "members.invalid_address", false),
        ("city", "members.invalid_address", false),
        ("state", "members.invalid_address", false),
        ("postcode", "members.invalid_address", false),
        ("country", "members.invalid_address", false),
        ("note", "members.invalid_note", false),
    ];

    private static JsonObject ValidBody() => new()
    {
        ["firstName"] = "Mei Ling",
        ["lastName"] = "Tan",
        ["chineseName"] = "陈美玲",
        ["dateEnrolled"] = "2026-12-04",
        ["expiryDate"] = "2027-12-04",
        ["memberTypeId"] = "M3",
        ["groupId"] = "FAMILY",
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
    public async Task Behavior_003_01_returns_201_with_the_new_member_and_the_body_reaches_the_gateway()
    {
        var koha = new FakeMemberGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, ValidBody());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = await ReadJsonAsync(response);
        Assert.Equal(
            ["cardNumber", "enrolmentFee", "enrolmentFeePayment", "firstName", "id", "lastName"],
            body.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.Equal("42", body.GetProperty("id").GetString());
        Assert.Equal("1043", body.GetProperty("cardNumber").GetString());
        Assert.Equal("Mei Ling", body.GetProperty("firstName").GetString());
        Assert.Equal("Tan", body.GetProperty("lastName").GetString());
        Assert.Equal(JsonValueKind.Number, body.GetProperty("enrolmentFee").ValueKind);
        Assert.Equal(0m, body.GetProperty("enrolmentFee").GetDecimal());
        Assert.Equal("none", body.GetProperty("enrolmentFeePayment").GetString());

        var member = koha.LastNewMember!;
        Assert.Equal("Mei Ling", member.FirstName);
        Assert.Equal("Tan", member.LastName);
        Assert.Equal("陈美玲", member.ChineseName);
        Assert.Equal(new DateOnly(2026, 12, 4), member.DateEnrolled);
        Assert.Equal(new DateOnly(2027, 12, 4), member.ExpiryDate);
        Assert.Equal("M3", member.MemberTypeId);
        Assert.Equal("FAMILY", member.GroupId);
        Assert.Equal(MemberGender.Female, member.Gender);
        Assert.Equal("900101011234", member.Ic);
        Assert.Equal("012-345 6789", member.Mobile);
        Assert.Equal("meiling@example.com", member.Email);
        Assert.Equal("12 Jalan Example", member.AddressLine1);
        Assert.Equal("Taman Example", member.AddressLine2);
        Assert.Equal("Kuala Lumpur", member.City);
        Assert.Equal("Wilayah Persekutuan", member.State);
        Assert.Equal("50000", member.Postcode);
        Assert.Equal("Malaysia", member.Country);
        Assert.Equal("Prefers a phone call.", member.Note);
    }

    [Theory]
    [InlineData(EnrolmentFeePayment.Recorded, "recorded")]
    [InlineData(EnrolmentFeePayment.NotConfirmed, "not_confirmed")]
    public async Task Behavior_003_25_returns_the_fee_of_the_member_type_and_the_state_of_its_payment(
        EnrolmentFeePayment payment,
        string expected)
    {
        var koha = new FakeMemberGateways { Payment = payment };
        await using var factory = HostWith(koha);
        var request = ValidBody();
        request["memberTypeId"] = "FEE";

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
        var koha = new FakeMemberGateways();
        await using var factory = HostWith(koha);
        var request = ValidBody();
        foreach (var entry in Fields.Where(candidate => !candidate.Required))
        {
            request.Remove(entry.Property);
        }

        using var response = await PostAsync(factory, request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Null(koha.LastNewMember!.Email);
        Assert.Null(koha.LastNewMember.Note);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"   \"")]
    [InlineData("\"\"")]
    public async Task Behavior_003_04_treats_an_optional_field_that_is_null_or_blank_as_absent(string value)
    {
        foreach (var entry in Fields.Where(candidate => !candidate.Required))
        {
            var koha = new FakeMemberGateways();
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
        var koha = new FakeMemberGateways();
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
        { "string", "\"member\"", "application/json" },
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
        var koha = new FakeMemberGateways();
        await using var factory = HostWith(koha);
        using var content = body is null ? null : new ByteArrayContent(Encoding.UTF8.GetBytes(body));
        if (content is not null && contentType is not null)
        {
            content.Headers.TryAddWithoutValidation("Content-Type", contentType);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, MembersRoute) { Content = content };

        using var response = await factory.CreateStaffClient().SendAsync(request, TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "members.invalid_request",
            "Invalid request",
            "The request must be a JSON object.");
        Assert.True(koha.Calls == 0, name);
    }

    [Theory]
    [InlineData("application/json; charset=utf-8")]
    [InlineData("Application/JSON")]
    public async Task Accepts_the_content_type_application_json_with_a_parameter_or_in_other_letter_case(string contentType)
    {
        await using var factory = HostWith(new FakeMemberGateways());
        using var content = new ByteArrayContent(Encoding.UTF8.GetBytes(ValidBody().ToJsonString()));
        content.Headers.TryAddWithoutValidation("Content-Type", contentType);

        using var response = await factory.CreateStaffClient().PostAsync(MembersRoute, content, TestContext.Current.CancellationToken);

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
        var koha = new FakeMemberGateways();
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
        var koha = new FakeMemberGateways();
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
    [InlineData("\\ud800", null, "members.invalid_first_name", "firstName")]
    [InlineData("Gold\\ud83d", null, "members.invalid_note", "note")]
    [InlineData("\\udc00", null, "members.invalid_email", "email", "note")]
    [InlineData("\\ud800", "gender", "members.invalid_chinese_name", "chineseName")]
    public async Task Behavior_003_04_returns_400_with_the_code_of_the_first_field_whose_string_has_an_unpaired_surrogate(
        string escaped,
        string? laterInvalidField,
        string code,
        params string[] properties)
    {
        var koha = new FakeMemberGateways();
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

        using var response = await factory.CreateStaffClient().PostAsync(MembersRoute, content, TestContext.Current.CancellationToken);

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
        var koha = new FakeMemberGateways();
        await using var factory = HostWith(koha);
        var request = ValidBody();
        request["firstName"] = "Mei__BAD__Ling";
        var parts = request.ToJsonString().Split("__BAD__");
        byte[] body = [.. Encoding.UTF8.GetBytes(parts[0]), 0xED, 0xA0, 0x80, .. Encoding.UTF8.GetBytes(parts[1])];
        using var content = new ByteArrayContent(body);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

        using var response = await factory.CreateStaffClient().PostAsync(MembersRoute, content, TestContext.Current.CancellationToken);

        const string code = "members.invalid_first_name";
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
        var koha = new FakeMemberGateways();
        await using var factory = HostWith(koha);
        var request = ValidBody();
        request["__NAME__"] = "x";
        var json = request.ToJsonString().Replace("\"__NAME__\"", $"\"{escapedName}\"", StringComparison.Ordinal);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        using var response = await factory.CreateStaffClient().PostAsync(MembersRoute, content, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("Mei Ling", koha.LastNewMember!.FirstName);
    }

    /// <summary>A contract name written with a valid escape, here <c>first\u004eame</c>, is still that name.</summary>
    [Fact]
    public async Task Behavior_003_04_reads_a_contract_name_that_is_written_with_a_valid_escape()
    {
        var koha = new FakeMemberGateways();
        await using var factory = HostWith(koha);
        var json = ValidBody().ToJsonString()
            .Replace("\"firstName\"", "\"first\\u004eame\"", StringComparison.Ordinal);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        using var response = await factory.CreateStaffClient().PostAsync(MembersRoute, content, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("Mei Ling", koha.LastNewMember!.FirstName);
    }

    /// <summary>When a property occurs twice, the last one counts, as with System.Text.Json's deserializer.</summary>
    [Fact]
    public async Task Behavior_003_04_reads_the_last_of_two_properties_with_the_same_name()
    {
        var koha = new FakeMemberGateways();
        await using var factory = HostWith(koha);
        var json = """{"firstName":"Ah Kow",""" + ValidBody().ToJsonString()[1..];
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        using var response = await factory.CreateStaffClient().PostAsync(MembersRoute, content, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("Mei Ling", koha.LastNewMember!.FirstName);
    }

    [Fact]
    public async Task Behavior_003_04_compares_property_names_exactly()
    {
        var koha = new FakeMemberGateways();
        await using var factory = HostWith(koha);
        var request = ValidBody();
        request.Remove("firstName");
        request["FirstName"] = "Mei Ling";

        using var response = await PostAsync(factory, request);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "members.invalid_first_name",
            "Invalid first name",
            "The first name must have from 1 to 255 characters.");
    }

    [Fact]
    public async Task Behavior_003_05_names_the_earlier_field_when_two_are_not_valid()
    {
        var koha = new FakeMemberGateways();
        await using var factory = HostWith(koha);
        var request = ValidBody();
        request["memberTypeId"] = "UNKNOWN";
        request["gender"] = "x";

        using var response = await PostAsync(factory, request);

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, "members.invalid_gender", "Invalid gender", "Choose Male or Female.");
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Behavior_003_07_returns_400_for_a_member_type_that_koha_does_not_list()
    {
        await using var factory = HostWith(new FakeMemberGateways());
        var request = ValidBody();
        request["memberTypeId"] = "STAFF";

        using var response = await PostAsync(factory, request);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "members.invalid_member_type",
            "Invalid member type",
            "Choose a member type from the list.");
    }

    [Fact]
    public async Task Behavior_003_17_returns_409_in_the_one_error_shape_when_the_ic_is_already_registered()
    {
        await using var factory = HostWith(new FakeMemberGateways
        {
            Added = AddMemberGatewayResult.Failed(AddMemberOutcome.IcAlreadyRegistered),
        });

        using var response = await PostAsync(factory, ValidBody());

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.Conflict,
            "members.ic_already_registered",
            "IC already registered",
            "Another member already has this IC.");
        Assert.DoesNotContain(factory.Logs.Entries, entry => entry.Level >= LogLevel.Error);
    }

    [Theory]
    [InlineData(AddMemberOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(AddMemberOutcome.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData(AddMemberOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Masks_each_koha_failure_of_the_create_with_its_status_and_logs_the_operation(
        AddMemberOutcome outcome,
        HttpStatusCode status)
    {
        await using var factory = HostWith(new FakeMemberGateways { Added = AddMemberGatewayResult.Failed(outcome) });

        using var response = await PostAsync(factory, ValidBody());

        await ProblemAssert.IsMaskedAsync(response, status);
        Assert.Contains(factory.Logs.Entries, entry => entry.Level == LogLevel.Error && entry.Message.Contains("members.add", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(ListOutcome.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData(ListOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Behavior_003_12_masks_a_failure_of_either_list_during_a_create(ListOutcome outcome, HttpStatusCode status)
    {
        var categoriesFail = new FakeMemberGateways { Categories = ListGatewayResult<PatronCategory>.Failed(outcome) };
        var groupsFail = new FakeMemberGateways { Groups = ListGatewayResult<GroupValue>.Failed(outcome) };

        foreach (var koha in new[] { categoriesFail, groupsFail })
        {
            await using var factory = HostWith(koha);

            using var response = await PostAsync(factory, ValidBody());

            await ProblemAssert.IsMaskedAsync(response, status);
            Assert.Null(koha.LastNewMember);
        }
    }

    [Fact]
    public async Task Behavior_003_21_returns_200_with_each_field_of_the_record_and_the_route_value_reaches_the_gateway()
    {
        var koha = new FakeMemberGateways
        {
            Member = GetMemberGatewayResult.Found(new GetMemberResponse(
                "42", "1043", "Mei Ling", "Tan", "陈美玲", "2026-12-04", "2027-12-04", "M3", "FAMILY", MemberGender.Female,
                "900101011234", "012-345 6789", "meiling@example.com", "12 Jalan Example", "Taman Example", "Kuala Lumpur",
                "Wilayah Persekutuan", "50000", "Malaysia", "Prefers a phone call.")),
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync($"{MembersRoute}/42", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = await ReadJsonAsync(response);
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                {
                  "id": "42", "cardNumber": "1043", "firstName": "Mei Ling", "lastName": "Tan", "chineseName": "陈美玲",
                  "dateEnrolled": "2026-12-04", "expiryDate": "2027-12-04", "memberTypeId": "M3", "groupId": "FAMILY",
                  "gender": "female", "ic": "900101011234", "mobile": "012-345 6789", "email": "meiling@example.com",
                  "addressLine1": "12 Jalan Example", "addressLine2": "Taman Example", "city": "Kuala Lumpur",
                  "state": "Wilayah Persekutuan", "postcode": "50000", "country": "Malaysia", "note": "Prefers a phone call."
                }
                """),
            JsonNode.Parse(body.GetRawText())));
        Assert.Equal(42, koha.LastMemberId!.Value);
    }

    [Theory]
    [InlineData(MemberGender.Male, "male")]
    [InlineData(null, null)]
    public async Task Behavior_003_22_returns_null_for_each_field_that_the_record_lacks(MemberGender? gender, string? expected)
    {
        await using var factory = HostWith(new FakeMemberGateways
        {
            Member = GetMemberGatewayResult.Found(new GetMemberResponse(
                "42", null, null, "Tan", null, null, null, null, null, gender, null, null, null, null, null, null, null, null, null, null)),
        });

        using var response = await factory.CreateStaffClient().GetAsync($"{MembersRoute}/42", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(20, body.EnumerateObject().Count());
        Assert.Equal(expected, body.GetProperty("gender").GetString());
        Assert.All(
            body.EnumerateObject().Where(property => property.Name is not ("id" or "lastName" or "gender")),
            property => Assert.Equal(JsonValueKind.Null, property.Value.ValueKind));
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
        var koha = new FakeMemberGateways();
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync($"{MembersRoute}/{id}", TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "members.invalid_identifier",
            "Invalid member identifier",
            "The member identifier must be a valid positive identifier.");
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Behavior_003_23_returns_404_with_the_number_in_the_detail_when_koha_has_no_such_patron()
    {
        await using var factory = HostWith(new FakeMemberGateways());

        using var response = await factory.CreateStaffClient().GetAsync($"{MembersRoute}/2147483647", TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.NotFound,
            "members.not_found",
            "Member not found",
            "No member was found with identifier 2147483647.");
    }

    [Theory]
    [InlineData(GetMemberOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(GetMemberOutcome.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData(GetMemberOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Behavior_003_24_masks_each_koha_failure_of_the_read_and_logs_the_operation(
        GetMemberOutcome outcome,
        HttpStatusCode status)
    {
        await using var factory = HostWith(new FakeMemberGateways { Member = GetMemberGatewayResult.Failed(outcome) });

        using var response = await factory.CreateStaffClient().GetAsync($"{MembersRoute}/42", TestContext.Current.CancellationToken);

        await ProblemAssert.IsMaskedAsync(response, status);
        Assert.Contains(factory.Logs.Entries, entry => entry.Level == LogLevel.Error && entry.Message.Contains("members.get", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Behavior_003_13_returns_the_member_types_without_staff_ordered_and_with_the_values_of_brief_004_null()
    {
        await using var factory = HostWith(new FakeMemberGateways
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

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/member-types", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = await ReadJsonAsync(response);
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""
                    [
                      {"id":"A","name":"Adult","enrolmentFee":30,"membershipMonths":null,"bookLimit":null,"loanDays":null,"renewals":null,"renewalDays":null,"finePerDay":null},
                      {"id":"B","name":"adult","enrolmentFee":12.5,"membershipMonths":null,"bookLimit":null,"loanDays":null,"renewals":null,"renewalDays":null,"finePerDay":null},
                      {"id":"D","name":"D","enrolmentFee":0,"membershipMonths":null,"bookLimit":null,"loanDays":null,"renewals":null,"renewalDays":null,"finePerDay":null},
                      {"id":"C","name":"Zebra","enrolmentFee":0,"membershipMonths":null,"bookLimit":null,"loanDays":null,"renewals":null,"renewalDays":null,"finePerDay":null}
                    ]
                    """),
                JsonNode.Parse(body.GetRawText())),
            body.GetRawText());
    }

    [Fact]
    public async Task Behavior_003_14_returns_the_groups_ordered_by_name()
    {
        await using var factory = HostWith(new FakeMemberGateways
        {
            Groups = ListGatewayResult<GroupValue>.Listed(
            [
                new GroupValue("SINGLE", "Single"),
                new GroupValue("FAMILY", "Family"),
                new GroupValue("NONE", ""),
            ]),
        });

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/member-groups", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""[{"id":"FAMILY","name":"Family"},{"id":"NONE","name":"NONE"},{"id":"SINGLE","name":"Single"}]"""),
                JsonNode.Parse(body.GetRawText())),
            body.GetRawText());
    }

    [Theory]
    [InlineData("/api/v1/member-types")]
    [InlineData("/api/v1/member-groups")]
    public async Task Behavior_003_19_returns_200_with_an_empty_list_when_koha_holds_none(string route)
    {
        await using var factory = HostWith(new FakeMemberGateways
        {
            Categories = ListGatewayResult<PatronCategory>.Listed([new PatronCategory("S", "Staff", 0m, IsStaff: true)]),
            Groups = ListGatewayResult<GroupValue>.Listed([]),
        });

        using var response = await factory.CreateStaffClient().GetAsync(route, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("[]", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("/api/v1/member-types", "members.list_types", ListOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData("/api/v1/member-types", "members.list_types", ListOutcome.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData("/api/v1/member-types", "members.list_types", ListOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    [InlineData("/api/v1/member-groups", "members.list_groups", ListOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData("/api/v1/member-groups", "members.list_groups", ListOutcome.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData("/api/v1/member-groups", "members.list_groups", ListOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Behavior_003_15_masks_each_koha_failure_of_a_list_and_logs_the_operation(
        string route,
        string operation,
        ListOutcome outcome,
        HttpStatusCode status)
    {
        await using var factory = HostWith(new FakeMemberGateways
        {
            Categories = ListGatewayResult<PatronCategory>.Failed(outcome),
            Groups = ListGatewayResult<GroupValue>.Failed(outcome),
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
        Assert.Equal("KohaListMemberGroupsAdapter", services.GetRequiredService<IListMemberGroupsGateway>().GetType().Name);
        Assert.Equal("KohaAddMemberAdapter", services.GetRequiredService<IAddMemberGateway>().GetType().Name);
        Assert.Equal("KohaGetMemberAdapter", services.GetRequiredService<IGetMemberGateway>().GetType().Name);
        Assert.Equal("KohaSearchMembersAdapter", services.GetRequiredService<ISearchMembersGateway>().GetType().Name);
        Assert.Equal("AddMemberUseCase", services.GetRequiredService<IAddMemberUseCase>().GetType().Name);
        Assert.Equal("GetMemberUseCase", services.GetRequiredService<IGetMemberUseCase>().GetType().Name);
        Assert.Equal("SearchMembersUseCase", services.GetRequiredService<ISearchMembersUseCase>().GetType().Name);
        Assert.Equal("ListMemberTypesUseCase", services.GetRequiredService<IListMemberTypesUseCase>().GetType().Name);
        Assert.Equal("ListMemberGroupsUseCase", services.GetRequiredService<IListMemberGroupsUseCase>().GetType().Name);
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
        var record = GetMemberGatewayResult.Found(new GetMemberResponse(
            "42", cardNumber, "Zqx18FirstName", "Zqx18LastName", "Zqx18陈美玲", "1987-03-29", "2093-11-17", "M3",
            "Zqx18Group", MemberGender.Female, "ZQX18IC907315", "Zqx18 Mobile 6127", "zqx18.email@zqx18.example",
            "Zqx18 Address One", "Zqx18 Address Two", "Zqx18City", "Zqx18State", "Zqx18Postcode", "Zqx18Country",
            "Zqx18 Note"));
        var added = AddMemberGatewayResult.Added(
            new AddedMember(FakeMemberGateways.Id(42), cardNumber, "Zqx18FirstName", "Zqx18LastName"));
        var groups = ListGatewayResult<GroupValue>.Listed([new GroupValue("Zqx18Group", "Zqx18GroupName")]);
        var hosts = new[]
        {
            new FakeMemberGateways { Member = record, Added = added, Groups = groups },
            new FakeMemberGateways { Added = AddMemberGatewayResult.Failed(AddMemberOutcome.IcAlreadyRegistered), Groups = groups },
            new FakeMemberGateways { Added = AddMemberGatewayResult.Failed(AddMemberOutcome.InvalidResponse), Groups = groups },
            new FakeMemberGateways { Added = added, Payment = EnrolmentFeePayment.NotConfirmed, Groups = groups },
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

            using (var response = await factory.CreateStaffClient().GetAsync($"{MembersRoute}/42", TestContext.Current.CancellationToken))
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

    private static string TitleOf(string code) => code switch
    {
        "members.invalid_first_name" => "Invalid first name",
        "members.invalid_last_name" => "Invalid last name",
        "members.invalid_chinese_name" => "Invalid Chinese name",
        "members.invalid_date_enrolled" => "Invalid Date Enrolled",
        "members.invalid_expiry_date" => "Invalid Expiry Date",
        "members.invalid_member_type" => "Invalid member type",
        "members.invalid_group" => "Invalid group",
        "members.invalid_gender" => "Invalid gender",
        "members.invalid_ic" => "Invalid IC",
        "members.invalid_mobile" => "Invalid mobile number",
        "members.invalid_email" => "Invalid email",
        "members.invalid_address" => "Invalid address",
        "members.invalid_note" => "Invalid note",
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, null),
    };

    private static string DetailOf(string code) => code switch
    {
        "members.invalid_first_name" => "The first name must have from 1 to 255 characters.",
        "members.invalid_last_name" => "The last name must have from 1 to 255 characters.",
        "members.invalid_chinese_name" => "The Chinese name must have at most 255 characters.",
        "members.invalid_date_enrolled" => "Date Enrolled must be a valid date.",
        "members.invalid_expiry_date" => "Expiry Date must be a valid date later than Date Enrolled.",
        "members.invalid_member_type" => "Choose a member type from the list.",
        "members.invalid_group" => "Choose a group from the list.",
        "members.invalid_gender" => "Choose Male or Female.",
        "members.invalid_ic" => "The IC must have from 1 to 32 letters and digits.",
        "members.invalid_mobile" => "The mobile number must have from 1 to 32 characters.",
        "members.invalid_email" => "The email must be a valid email address.",
        "members.invalid_address" => "Each part of the address must have at most 255 characters, and the postcode at most 32.",
        "members.invalid_note" => "The note must have at most 1000 characters and must not contain < or >.",
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, null),
    };

    private static ApiTestHostFactory HostWith(FakeMemberGateways koha) =>
        new(services =>
        {
            services.RemoveAll<IListPatronCategoriesGateway>();
            services.RemoveAll<IListMemberGroupsGateway>();
            services.RemoveAll<IAddMemberGateway>();
            services.RemoveAll<IGetMemberGateway>();
            services.RemoveAll<IListMemberTypeLimitsGateway>();
            services.AddSingleton<IListPatronCategoriesGateway>(koha);
            services.AddSingleton<IListMemberGroupsGateway>(koha);
            services.AddSingleton<IAddMemberGateway>(koha);
            services.AddSingleton<IGetMemberGateway>(koha);
            services.AddSingleton<IListMemberTypeLimitsGateway>(koha);
        });

    private static Task<HttpResponseMessage> PostAsync(ApiTestHostFactory factory, JsonObject body)
    {
        var content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        return factory.CreateStaffClient().PostAsync(MembersRoute, content, TestContext.Current.CancellationToken);
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement.Clone();
}
