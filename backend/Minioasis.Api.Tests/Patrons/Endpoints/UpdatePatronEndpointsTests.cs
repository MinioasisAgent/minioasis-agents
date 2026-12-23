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
using Minioasis.Application.Shared.Errors;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Api.Tests.Patrons.Endpoints;

/// <summary>
/// <c>PUT /api/v1/patrons/{id}</c> (brief 009, part 3), with only the Koha gateways replaced.
/// </summary>
public sealed class UpdatePatronEndpointsTests
{
    private const string PatronsRoute = "/api/v1/patrons";

    private static JsonObject ValidBody() => new()
    {
        ["firstName"] = "Mei Ling",
        ["lastName"] = "Tan",
        ["gender"] = "female",
        ["idNumber"] = "900101-01-1234",
        ["mobile"] = "012-345 6789",
        ["email"] = "  ",
        ["note"] = null,
    };

    [Fact]
    public async Task Rule_009_5_returns_204_without_a_body_and_the_route_value_and_the_body_reach_the_gateway()
    {
        var stored = new StoredPatron("M3", "BRANCH2", "2026-12-04", "2027-12-03", null, []);
        var koha = new FakePatronGateways { Stored = stored };
        await using var factory = HostWith(koha);

        using var response = await PutAsync(factory, "42", ValidBody());

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        var (id, patron, sent) = koha.LastUpdate!.Value;
        Assert.Equal(42, id.Value);
        Assert.Equal(42, koha.LastPatronId!.Value);
        Assert.Same(stored, sent);
        Assert.Equal("Mei Ling", patron.FirstName);
        Assert.Equal("900101011234", patron.IdNumber);
        Assert.Null(patron.Email);
        Assert.Null(patron.Note);
    }

    [Fact]
    public async Task Every_field_of_the_body_reaches_the_gateway_in_its_own_place()
    {
        var koha = new FakePatronGateways { Stored = new StoredPatron("M3", "MAIN", null, null, null, []) };
        await using var factory = HostWith(koha);

        using var response = await PutAsync(factory, "42", DistinctiveBody());

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var patron = koha.LastUpdate!.Value.Details;
        Assert.Equal(
            [
                "Zqx18FirstName", "Zqx18LastName", "Zqx18陈美玲", "Female", "ZQX18IC907315", "Zqx18 Mobile 6127",
                "zqx18.email@zqx18.example", "Zqx18 Address One", "Zqx18 Address Two", "Zqx18City", "Zqx18State",
                "Zqx18Postcode", "Zqx18Country", "Zqx18 Note",
            ],
            [
                patron.FirstName, patron.LastName, patron.ChineseName, patron.Gender.ToString(), patron.IdNumber, patron.Mobile,
                patron.Email, patron.AddressLine1, patron.AddressLine2, patron.City, patron.State,
                patron.Postcode, patron.Country, patron.Note,
            ]);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("01")]
    [InlineData("abc")]
    [InlineData("2147483648")]
    public async Task Rule_009_1_returns_400_for_an_invalid_identifier_without_calling_koha(string id)
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);

        using var response = await PutAsync(factory, id, ValidBody());

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "patrons.invalid_identifier",
            "Invalid patron identifier",
            "The patron identifier must be a valid positive identifier.");
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task An_empty_identifier_matches_the_route_of_add_patron_and_returns_405()
    {
        await using var factory = HostWith(new FakePatronGateways());
        var content = new StringContent(ValidBody().ToJsonString(), Encoding.UTF8, "application/json");

        using var response = await factory.CreateStaffClient().PutAsync(PatronsRoute, content, TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.MethodNotAllowed,
            "method_not_allowed",
            "Method not allowed",
            "This resource does not support the request method.");
        Assert.Equal(["POST"], response.Content.Headers.Allow);
    }

    [Fact]
    public async Task Rule_009_2_returns_400_for_a_missing_required_field_without_calling_koha()
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);
        var body = ValidBody();
        body.Remove("idNumber");

        using var response = await PutAsync(factory, "42", body);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "patrons.invalid_id_number",
            "Invalid ID",
            "The ID must have from 1 to 32 letters and digits.");
        Assert.Equal(0, koha.Calls);
    }

    /// <summary>
    /// Rule 4 of brief 028: an edit changes no patron type, date, or group. The contract's <c>PatronUpdate</c> names none
    /// of them, so a body that holds one is refused like any property that the contract does not name, and the happy path
    /// of rule 5 of brief 009 shows that the stored record the gateway read is the one the change is built from.
    /// </summary>
    [Theory]
    [InlineData("patronTypeId")]
    [InlineData("dateEnrolled")]
    [InlineData("expiryDate")]
    [InlineData("groupId")]
    public async Task Rule_028_4_refuses_a_patron_type_a_date_or_a_group_in_the_body_without_calling_koha(string property)
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);
        var body = ValidBody();
        body[property] = "NOPE";

        using var response = await PutAsync(factory, "42", body);

        await ProblemAssert.IsInvalidRequestAsync(response);
        Assert.Equal(0, koha.Calls);
    }

    public static TheoryData<string, StoredPatron?, UpdatePatronOutcome> NotFoundCases => new()
    {
        { "no such patron", null, UpdatePatronOutcome.Updated },
        { "staff patron", new StoredPatron("STAFF", "MAIN", null, null, null, []), UpdatePatronOutcome.Updated },
        { "deleted before the change", new StoredPatron("M3", "MAIN", null, null, null, []), UpdatePatronOutcome.NotFound },
    };

    [Theory]
    [MemberData(nameof(NotFoundCases))]
    public async Task Rule_009_4_returns_404_with_the_number_in_the_detail(
        string name,
        StoredPatron? stored,
        UpdatePatronOutcome updated)
    {
        var koha = new FakePatronGateways { Stored = stored, Updated = updated };
        await using var factory = HostWith(koha);

        using var response = await PutAsync(factory, "42", ValidBody());

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.NotFound,
            "patrons.not_found",
            "Patron not found",
            "No patron was found with identifier 42.");
        Assert.True(name == "deleted before the change" || koha.LastUpdate is null, $"{name}: the change was sent.");
    }

    [Fact]
    public async Task Rule_009_7_returns_409_when_the_id_number_is_already_registered()
    {
        await using var factory = HostWith(new FakePatronGateways { Updated = UpdatePatronOutcome.IdNumberAlreadyRegistered });

        using var response = await PutAsync(factory, "42", ValidBody());

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.Conflict,
            "patrons.id_number_already_registered",
            "ID already registered",
            "Another patron already has this ID.");
        Assert.DoesNotContain(factory.Logs.Entries, entry => entry.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task The_unmodified_host_resolves_the_koha_gateway_and_the_use_case()
    {
        await using var factory = new ApiTestHostFactory();
        _ = factory.Server;
        using var scope = factory.Services.CreateScope();

        Assert.Equal("KohaUpdatePatronAdapter", scope.ServiceProvider.GetRequiredService<IUpdatePatronGateway>().GetType().Name);
        Assert.Equal("UpdatePatronUseCase", scope.ServiceProvider.GetRequiredService<UpdatePatronUseCase>().GetType().Name);
    }

    /// <summary>
    /// Every value that the test searches the log for is one that a log line cannot hold by chance: each text holds the
    /// marker <c>Zqx18</c>.
    /// </summary>
    [Fact]
    public async Task Logs_no_value_of_a_request_field_on_success_and_failure_paths()
    {
        var hosts = new[]
        {
            new FakePatronGateways(),
            new FakePatronGateways { Updated = UpdatePatronOutcome.IdNumberAlreadyRegistered },
            new FakePatronGateways { UpdateFailure = new KohaFailedException(KohaErrorDefinitions.InvalidResponse, "Koha updatePatron answered with status 200, but the answer cannot be used.") },
            new FakePatronGateways { Stored = null },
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
        string[] values = ["Zqx18", "陈美玲", "zqx18-ic-907315", "ZQX18IC907315", "zqx18.email@zqx18.example"];
        var logged = text.ToString();
        Assert.All(values, value => Assert.DoesNotContain(value, logged, StringComparison.Ordinal));
    }

    private static JsonObject DistinctiveBody() => new()
    {
        ["firstName"] = "Zqx18FirstName",
        ["lastName"] = "Zqx18LastName",
        ["chineseName"] = "Zqx18陈美玲",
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

    private static ApiTestHostFactory HostWith(FakePatronGateways koha) =>
        new(services =>
        {
            services.RemoveAll<IListPatronCategoriesGateway>();
            services.RemoveAll<IUpdatePatronGateway>();
            services.AddSingleton<IListPatronCategoriesGateway>(koha);
            services.AddSingleton<IUpdatePatronGateway>(koha);
        });

    private static Task<HttpResponseMessage> PutAsync(ApiTestHostFactory factory, string id, JsonObject body)
    {
        var content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        return factory.CreateStaffClient().PutAsync($"{PatronsRoute}/{id}", content, TestContext.Current.CancellationToken);
    }
}
