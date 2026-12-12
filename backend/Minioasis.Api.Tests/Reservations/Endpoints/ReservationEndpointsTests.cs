using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Minioasis.Api.Tests.Patrons.TestDoubles;
using Minioasis.Api.Tests.Reservations.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Outcomes;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Shared.Outcomes;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Api.Tests.Reservations.Endpoints;

/// <summary>
/// The four reservation routes of brief 023 through the real endpoints, mapper, and use cases, with only the gateways
/// replaced (TS-005).
/// </summary>
public sealed class ReservationEndpointsTests
{
    [Fact]
    public async Task Lists_the_patrons_reservations_with_each_state_oldest_first()
    {
        var koha = new FakeReservationGateways
        {
            PatronReservations = ListPatronReservationsGatewayResult.Listed(
            [
                FakeReservationGateways.Reservation(38, priority: 2),
                FakeReservationGateways.Reservation(37, status: "W", priority: 0, barcode: "MO-0001", lastDay: new DateOnly(2026, 12, 15)),
                FakeReservationGateways.Reservation(39, status: "T", priority: 0),
            ]),
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/reservations", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await AssertJsonAsync(
            response,
            """
            {
              "reservations": [
                { "id": "37", "titleId": "977", "title": null, "reservedOn": "2026-12-11", "state": "readyForPickup",
                  "queuePosition": null, "barcode": "MO-0001", "lastDay": "2026-12-15" },
                { "id": "38", "titleId": "977", "title": null, "reservedOn": "2026-12-11", "state": "queued",
                  "queuePosition": 2, "barcode": null, "lastDay": null },
                { "id": "39", "titleId": "977", "title": null, "reservedOn": "2026-12-11", "state": "settingAside",
                  "queuePosition": null, "barcode": null, "lastDay": null }
              ]
            }
            """);
        Assert.Equal(42, koha.LastPatronId!.Value);
    }

    [Fact]
    public async Task Places_a_reservation_and_answers_201_with_it()
    {
        var koha = new FakeReservationGateways();
        await using var factory = HostWith(koha);

        using var response = await PlaceAsync(factory, "42", """{"titleId":"977","other":1}""");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        await AssertJsonAsync(
            response,
            """
            { "id": "36", "titleId": "977", "title": "The Little Prince", "reservedOn": "2026-12-11", "state": "queued",
              "queuePosition": 2, "barcode": null, "lastDay": null }
            """);
        Assert.Equal(977, koha.LastTitleId!.Value);
        Assert.Equal(1, koha.Writes);
    }

    [Fact]
    public async Task Cancels_a_queued_reservation_and_answers_204()
    {
        var koha = new FakeReservationGateways
        {
            PatronReservations = ListPatronReservationsGatewayResult.Listed([FakeReservationGateways.Reservation(36)]),
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().DeleteAsync("/api/v1/patrons/42/reservations/36", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.Equal(36, koha.LastReservationId!.Value);
    }

    [Fact]
    public async Task Lists_the_books_ready_for_pickup_with_the_total_and_the_patron_to_contact()
    {
        var koha = new FakeReservationGateways
        {
            Ready = ListReadyReservationsGatewayResult.Listed(
                21,
                [
                    new ReadyReservation(
                        ReservationId.TryCreate(37, out var id) ? id : throw new InvalidOperationException(),
                        977,
                        "The Little Prince",
                        "MO-0001",
                        new ReadyPatron(PatronId.TryCreate(42, out var patron) ? patron : throw new InvalidOperationException(), "1043", "Mei Ling", "Tan", "012-3456789"),
                        new DateOnly(2026, 12, 11),
                        new DateOnly(2026, 12, 15)),
                ]),
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/reservations/ready?page=2&pageSize=20", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await AssertJsonAsync(
            response,
            """
            {
              "total": 21,
              "reservations": [
                { "id": "37", "titleId": "977", "title": "The Little Prince", "barcode": "MO-0001",
                  "patron": { "id": "42", "cardNumber": "1043", "name": "Mei Ling Tan", "mobile": "012-3456789" },
                  "readySince": "2026-12-11", "lastDay": "2026-12-15" }
              ]
            }
            """);
        Assert.Equal((2, 20), (koha.LastPage!.Number, koha.LastPage.Size));
    }

    public static TheoryData<string, string?, string?> MalformedBodies => new()
    {
        { "no body", null, null },
        { "array", """["977"]""", "application/json" },
        { "not JSON", "titleId=977", "application/json" },
        { "titleId missing", """{"title":"977"}""", "application/json" },
        { "titleId number", """{"titleId":977}""", "application/json" },
        { "titleId null", """{"titleId":null}""", "application/json" },
    };

    [Theory]
    [MemberData(nameof(MalformedBodies))]
    public async Task Returns_400_invalid_request_for_a_malformed_body_without_calling_koha(string name, string? body, string? contentType)
    {
        var koha = new FakeReservationGateways();
        await using var factory = HostWith(koha);
        using var content = body is null ? null : new ByteArrayContent(Encoding.UTF8.GetBytes(body));
        if (content is not null && contentType is not null)
        {
            content.Headers.TryAddWithoutValidation("Content-Type", contentType);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/patrons/42/reservations") { Content = content };
        using var response = await factory.CreateStaffClient().SendAsync(request, TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, "reservations.invalid_request", "Invalid request", "The request must be a JSON object.");
        Assert.True(koha.Calls == 0, name);
    }

    [Theory]
    [InlineData("POST", "/api/v1/patrons/42/reservations", """{"titleId":"0977"}""")]
    [InlineData("DELETE", "/api/v1/patrons/42/reservations/abc", null)]
    public async Task Rule_023_1_returns_400_invalid_identifier_for_a_title_or_reservation_id_without_calling_koha(string method, string path, string? body)
    {
        var koha = new FakeReservationGateways();
        await using var factory = HostWith(koha);
        using var request = new HttpRequestMessage(new HttpMethod(method), path)
        {
            Content = body is null ? null : new StringContent(body, Encoding.UTF8, "application/json"),
        };

        using var response = await factory.CreateStaffClient().SendAsync(request, TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.BadRequest, "reservations.invalid_identifier", "Invalid identifier", "The identifier must be a valid positive identifier.");
        Assert.Equal(0, koha.Calls);
    }

    [Theory]
    [InlineData("GET", "/api/v1/patrons/007/reservations")]
    [InlineData("POST", "/api/v1/patrons/007/reservations")]
    [InlineData("DELETE", "/api/v1/patrons/007/reservations/36")]
    public async Task Rule_023_1_returns_400_for_an_invalid_patron_id_without_calling_koha(string method, string path)
    {
        var koha = new FakeReservationGateways();
        await using var factory = HostWith(koha);
        using var request = new HttpRequestMessage(new HttpMethod(method), path)
        {
            Content = method == "POST" ? new StringContent("""{"titleId":"977"}""", Encoding.UTF8, "application/json") : null,
        };

        using var response = await factory.CreateStaffClient().SendAsync(request, TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "patrons.invalid_identifier",
            "Invalid patron identifier",
            "The patron identifier must be a valid positive identifier.");
        Assert.Equal(0, koha.Calls);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?page=1")]
    [InlineData("?page=0&pageSize=20")]
    [InlineData("?page=1&pageSize=101")]
    public async Task Rule_023_1_returns_400_invalid_page_without_calling_koha(string query)
    {
        var koha = new FakeReservationGateways();
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync($"/api/v1/reservations/ready{query}", TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.BadRequest, "reservations.invalid_page", "Invalid page", "The page must be at least 1, and the page size from 1 to 100.");
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Rule_023_3_returns_404_title_not_found()
    {
        await using var factory = HostWith(new FakeReservationGateways { Copies = ListTitleCopiesGatewayResult.Failed(ListTitleCopiesOutcome.TitleNotFound) });

        using var response = await PlaceAsync(factory, "42", """{"titleId":"977"}""");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.NotFound, "reservations.title_not_found", "Title not found", "This title is no longer in the catalogue.");
    }

    [Fact]
    public async Task Rule_023_7_returns_404_for_a_reservation_that_the_patron_does_not_hold_and_writes_nothing()
    {
        var koha = new FakeReservationGateways
        {
            PatronReservations = ListPatronReservationsGatewayResult.Listed([FakeReservationGateways.Reservation(36)]),
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().DeleteAsync("/api/v1/patrons/42/reservations/99", TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.NotFound, "reservations.not_found", "Reservation not found", "This reservation no longer exists.");
        Assert.Equal(0, koha.Writes);
    }

    [Fact]
    public async Task Rule_023_7_returns_409_ready_for_pickup_for_a_reservation_that_is_not_queued()
    {
        var koha = new FakeReservationGateways
        {
            PatronReservations = ListPatronReservationsGatewayResult.Listed([FakeReservationGateways.Reservation(36, status: "W", priority: 0)]),
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().DeleteAsync("/api/v1/patrons/42/reservations/36", TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.Conflict,
            "reservations.ready_for_pickup",
            "Ready for pickup",
            "This book is waiting for the patron. Koha cancels the reservation after its last day.");
        Assert.Equal(0, koha.Writes);
    }

    public static TheoryData<PlaceReservationOutcome, string, string, string> Refusals => new()
    {
        { PlaceReservationOutcome.PatronExpired, "reservations.patron_expired", "Membership expired", "This patron's membership has expired, so the patron cannot reserve." },
        { PlaceReservationOutcome.LimitReached, "reservations.limit_reached", "Reservation limit reached", "This patron holds as many reservations as the patron type allows." },
        { PlaceReservationOutcome.AlreadyReserved, "reservations.already_reserved", "Already reserved", "This patron has already reserved this title." },
        { PlaceReservationOutcome.PatronOwes, "reservations.patron_owes", "Patron owes money", "This patron owes more than Koha allows for reserving." },
        { PlaceReservationOutcome.PatronBlocked, "reservations.patron_blocked", "Patron cannot reserve", "Koha does not allow this patron to reserve now because of a restriction." },
    };

    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task Rule_023_6_returns_409_with_the_title_and_detail_of_each_refusal(PlaceReservationOutcome outcome, string code, string title, string detail)
    {
        await using var factory = HostWith(new FakeReservationGateways { Placed = PlaceReservationGatewayResult.Failed(outcome) });

        using var response = await PlaceAsync(factory, "42", """{"titleId":"977"}""");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.Conflict, code, title, detail);
    }

    [Fact]
    public async Task Rule_023_6_a_refusal_for_another_reason_names_kohas_code()
    {
        await using var factory = HostWith(new FakeReservationGateways { Placed = PlaceReservationGatewayResult.Refused("ageRestricted") });

        using var response = await PlaceAsync(factory, "42", """{"titleId":"977"}""");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.Conflict, "reservations.refused", "Reservation refused", "Koha does not allow this reservation (ageRestricted). Tell the maintainer.");
    }

    [Fact]
    public async Task Rules_023_3_and_4_return_409_for_no_copies_and_for_a_copy_on_the_shelf_without_a_write()
    {
        var noCopies = new FakeReservationGateways { Copies = ListTitleCopiesGatewayResult.Listed(null, []) };
        var onShelf = new FakeReservationGateways
        {
            Copies = ListTitleCopiesGatewayResult.Listed(
                "The Little Prince",
                [new TitleCopy(Minioasis.Application.Items.Models.ItemId.TryCreate(1010, out var item) ? item : throw new InvalidOperationException(), 0, 0, 0, CheckedOut: false)]),
        };
        await using var noCopiesHost = HostWith(noCopies);
        await using var onShelfHost = HostWith(onShelf);

        using var first = await PlaceAsync(noCopiesHost, "42", """{"titleId":"977"}""");
        using var second = await PlaceAsync(onShelfHost, "42", """{"titleId":"977"}""");

        await ProblemAssert.HasShapeAsync(first, HttpStatusCode.Conflict, "reservations.no_copies", "No copies", "This title has no copies that can be lent.");
        await ProblemAssert.HasShapeAsync(
            second, HttpStatusCode.Conflict, "reservations.copy_on_shelf", "Copy on the shelf", "A copy of this title is on the shelf. Lend that copy instead.");
        Assert.Equal(0, noCopies.Writes + onShelf.Writes);
    }

    [Theory]
    [InlineData(PlaceReservationOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(PlaceReservationOutcome.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData(PlaceReservationOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Rule_023_9_masks_each_koha_failure_of_the_reservation_and_logs_the_operation(PlaceReservationOutcome outcome, HttpStatusCode status)
    {
        await using var factory = HostWith(new FakeReservationGateways { Placed = PlaceReservationGatewayResult.Failed(outcome) });

        using var response = await PlaceAsync(factory, "42", """{"titleId":"977"}""");

        await ProblemAssert.IsMaskedAsync(response, status);
        Assert.Contains(factory.Logs.Entries, entry => entry.Level == LogLevel.Error && entry.Message.Contains("reservations.place", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Rule_023_9_masks_a_koha_failure_of_each_other_route()
    {
        var koha = new FakeReservationGateways
        {
            PatronReservations = ListPatronReservationsGatewayResult.Failed(ListPatronReservationsOutcome.Unavailable),
            Ready = ListReadyReservationsGatewayResult.Failed(ListOutcome.Unavailable),
        };
        await using var factory = HostWith(koha);
        var client = factory.CreateStaffClient();

        using var listed = await client.GetAsync("/api/v1/patrons/42/reservations", TestContext.Current.CancellationToken);
        using var cancelled = await client.DeleteAsync("/api/v1/patrons/42/reservations/36", TestContext.Current.CancellationToken);
        using var ready = await client.GetAsync("/api/v1/reservations/ready?page=1&pageSize=20", TestContext.Current.CancellationToken);

        foreach (var response in new[] { listed, cancelled, ready })
        {
            await ProblemAssert.IsMaskedAsync(response, HttpStatusCode.ServiceUnavailable);
        }
    }

    [Fact]
    public async Task Refuses_each_route_without_staff_sign_in_without_calling_koha()
    {
        var koha = new FakeReservationGateways();
        await using var factory = HostWith(koha);
        var client = factory.CreateClient();
        using var content = new StringContent("""{"titleId":"977"}""", Encoding.UTF8, "application/json");

        using var listed = await client.GetAsync("/api/v1/patrons/42/reservations", TestContext.Current.CancellationToken);
        using var placed = await client.PostAsync("/api/v1/patrons/42/reservations", content, TestContext.Current.CancellationToken);
        using var cancelled = await client.DeleteAsync("/api/v1/patrons/42/reservations/36", TestContext.Current.CancellationToken);
        using var ready = await client.GetAsync("/api/v1/reservations/ready?page=1&pageSize=20", TestContext.Current.CancellationToken);

        Assert.All(new[] { listed, placed, cancelled, ready }, response => Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode));
        Assert.Equal(0, koha.Calls);
    }

    private static async Task AssertJsonAsync(HttpResponseMessage response, string expected)
    {
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), body), body?.ToJsonString());
    }

    private static ApiTestHostFactory HostWith(FakeReservationGateways koha, FakeStandingGateways? standing = null) =>
        new(services =>
        {
            services.RemoveAll<IGetPatronGateway>();
            services.RemoveAll<IListPatronReservationsGateway>();
            services.RemoveAll<IPlaceReservationGateway>();
            services.RemoveAll<ICancelReservationGateway>();
            services.RemoveAll<IListReadyReservationsGateway>();
            services.AddSingleton<IGetPatronGateway>(koha);
            services.AddSingleton<IListPatronReservationsGateway>(koha);
            services.AddSingleton<IPlaceReservationGateway>(koha);
            services.AddSingleton<ICancelReservationGateway>(koha);
            services.AddSingleton<IListReadyReservationsGateway>(koha);
            services.AddStanding(standing ?? new());
        });

    private static Task<HttpResponseMessage> PlaceAsync(ApiTestHostFactory factory, string id, string body)
    {
        var content = new StringContent(body, Encoding.UTF8, "application/json");
        return factory.CreateStaffClient().PostAsync($"/api/v1/patrons/{id}/reservations", content, TestContext.Current.CancellationToken);
    }
}
