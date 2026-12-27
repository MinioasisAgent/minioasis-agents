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
using Minioasis.Application.Returns.Models;
using Minioasis.Application.Shared.Models;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Api.Tests.Reservations.Endpoints;

/// <summary>
/// The six reservation routes of brief 023 through the real endpoints, mapper, and use cases, with only the gateways
/// replaced (TS-005).
/// </summary>
public sealed class ReservationEndpointsTests
{
    [Fact]
    public async Task Lists_the_patrons_reservations_with_each_state_oldest_first()
    {
        var koha = new FakeReservationGateways
        {
            PatronReservations =
            [
                FakeReservationGateways.Reservation(38, priority: 2),
                FakeReservationGateways.Reservation(37, status: "W", priority: 0, barcode: "MO-0001", lastDay: new DateOnly(2026, 12, 15)),
                FakeReservationGateways.Reservation(39, status: "T", priority: 0),
            ],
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

        using var response = await PlaceAsync(factory, "42", """{"titleId":"977"}""");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        await AssertJsonAsync(
            response,
            """
            { "id": "36", "titleId": "977", "title": "The Little Prince", "reservedOn": "2026-12-11", "state": "queued",
              "queuePosition": 2, "barcode": null, "lastDay": null, "copyOnShelf": false }
            """);
        Assert.Equal(977, koha.LastTitleId!.Value);
        Assert.Equal(1, koha.Writes);
    }

    [Fact]
    public async Task Cancels_a_queued_reservation_and_answers_204()
    {
        var koha = new FakeReservationGateways
        {
            PatronReservations = [FakeReservationGateways.Reservation(36)],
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
            Ready = new ListedPage<ReadyReservation>(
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

    public static TheoryData<string, string?, string?> RefusedBodies => new()
    {
        { "titleId missing", """{"title":"977"}""", "application/json" },
        { "titleId null", """{"titleId":null}""", "application/json" },
    };

    [Theory]
    [MemberData(nameof(RefusedBodies))]
    public async Task Returns_400_invalid_request_for_a_refused_body_without_calling_koha(string name, string? body, string? contentType)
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

        await ProblemAssert.IsInvalidRequestAsync(response);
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
        await using var factory = HostWith(new FakeReservationGateways { Copies = null });

        using var response = await PlaceAsync(factory, "42", """{"titleId":"977"}""");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.NotFound, "reservations.title_not_found", "Title not found", "This title is no longer in the catalogue.");
    }

    [Fact]
    public async Task Rule_023_7_returns_404_for_a_reservation_that_the_patron_does_not_hold_and_writes_nothing()
    {
        var koha = new FakeReservationGateways
        {
            PatronReservations = [FakeReservationGateways.Reservation(36)],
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
            PatronReservations = [FakeReservationGateways.Reservation(36, status: "W", priority: 0)],
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().DeleteAsync("/api/v1/patrons/42/reservations/36", TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.Conflict,
            "reservations.ready_for_pickup",
            "Ready for pickup",
            "This book is waiting for the patron. The reservation ends after its last day.");
        Assert.Equal(0, koha.Writes);
    }

    public static TheoryData<PlaceReservationOutcome, string, string, string> Refusals => new()
    {
        { PlaceReservationOutcome.PatronExpired, "reservations.patron_expired", "Membership expired", "This patron's membership has expired, so the patron cannot reserve." },
        { PlaceReservationOutcome.LimitReached, "reservations.limit_reached", "Reservation limit reached", "This patron holds as many reservations as the patron type allows." },
        { PlaceReservationOutcome.AlreadyReserved, "reservations.already_reserved", "Already reserved", "This patron has already reserved this title." },
        { PlaceReservationOutcome.PatronOwes, "reservations.patron_owes", "Patron owes money", "This patron owes more than the library allows for reserving." },
        { PlaceReservationOutcome.PatronBlocked, "reservations.patron_blocked", "Patron cannot reserve", "This patron cannot reserve now because of a restriction." },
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
            response, HttpStatusCode.Conflict, "reservations.refused", "Reservation refused", "This reservation is not allowed (ageRestricted). Tell the maintainer.");
    }

    [Fact]
    public async Task Rule_023_3_returns_409_for_no_copies_without_a_write()
    {
        var noCopies = new FakeReservationGateways { Copies = new TitleCopies(null, []) };
        await using var factory = HostWith(noCopies);

        using var response = await PlaceAsync(factory, "42", """{"titleId":"977"}""");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.Conflict, "reservations.no_copies", "No copies", "This title has no copies that can be checked out.");
        Assert.Equal(0, noCopies.Writes);
    }

    [Fact]
    public async Task Rule_023_4_a_copy_on_the_shelf_is_reserved_and_the_answer_says_so()
    {
        var onShelf = new FakeReservationGateways
        {
            Copies = new TitleCopies("The Little Prince", [FakeReservationGateways.Copy(1010, checkedOut: false)]),
        };
        await using var factory = HostWith(onShelf);

        using var response = await PlaceAsync(factory, "42", """{"titleId":"977"}""");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
        Assert.True(body["copyOnShelf"]!.GetValue<bool>());
        Assert.Equal(1, onShelf.Writes);
    }

    [Fact]
    public async Task Rule_023_10_lists_the_titles_to_fetch_with_their_copies_on_the_shelf_and_the_first_patron()
    {
        var koha = new FakeReservationGateways
        {
            Copies = new TitleCopies(
                "The Little Prince",
                [FakeReservationGateways.Copy(1010, checkedOut: true), FakeReservationGateways.Copy(1012, checkedOut: false)]),
            AllReservations =
            [
                new ReservationWithPatron(
                    FakeReservationGateways.Reservation(36),
                    new ReturnPatron(PatronId.TryCreate(42, out var patron) ? patron : throw new InvalidOperationException(), "1043", "Mei Ling", "Tan")),
            ],
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/reservations/to-fetch?page=1&pageSize=20", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await AssertJsonAsync(
            response,
            """
            {
              "total": 1,
              "titles": [
                { "titleId": "977", "title": "The Little Prince", "barcodes": ["MO-1012"],
                  "patron": { "id": "42", "cardNumber": "1043", "name": "Mei Ling Tan" }, "reservedOn": "2026-12-11" }
              ]
            }
            """);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?page=0&pageSize=20")]
    [InlineData("?page=1&pageSize=101")]
    public async Task Rule_023_1_an_invalid_page_of_the_titles_to_fetch_is_400_without_calling_koha(string query)
    {
        var koha = new FakeReservationGateways();
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync($"/api/v1/reservations/to-fetch{query}", TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.BadRequest, "reservations.invalid_page", "Invalid page", "The page must be at least 1, and the page size from 1 to 100.");
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Rule_023_9_a_failure_of_koha_in_the_list_to_fetch_is_masked()
    {
        var koha = new FakeReservationGateways
        {
            AllReservations = [new ReservationWithPatron(FakeReservationGateways.Reservation(36), null)],
            ShelfFailure = KohaFailure.Unavailable(),
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/reservations/to-fetch?page=1&pageSize=20", TestContext.Current.CancellationToken);

        await ProblemAssert.IsMaskedAsync(response, HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task Rule_023_11_sets_a_copy_aside_and_answers_200_with_the_barcode_and_the_patron()
    {
        var koha = new FakeReservationGateways
        {
            TitleReservations = [FakeReservationGateways.Reservation(36)],
            SetAside = SetAsideCopyGatewayResult.SetAsideFor(
                new ReturnPatron(PatronId.TryCreate(42, out var patron) ? patron : throw new InvalidOperationException(), "1043", "Mei Ling", "Tan")),
        };
        await using var factory = HostWith(koha);

        using var response = await SetAsideAsync(factory, """{"barcode":" MO-1012 "}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await AssertJsonAsync(response, """{ "barcode": "MO-1012", "patron": { "id": "42", "cardNumber": "1043", "name": "Mei Ling Tan" } }""");
        Assert.Equal(1, koha.Writes);
    }

    [Theory]
    [InlineData("""{}""")]
    [InlineData("""{"barcode":12}""")]
    [InlineData("""{"barcode":"MO-1012","itemId":3}""")]
    [InlineData("""[]""")]
    public async Task Rule_023_11_a_body_that_is_not_an_object_with_a_string_barcode_is_an_invalid_request(string body)
    {
        var koha = new FakeReservationGateways();
        await using var factory = HostWith(koha);

        using var response = await SetAsideAsync(factory, body);

        await ProblemAssert.IsInvalidRequestAsync(response);
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Rule_023_11_an_empty_barcode_is_400_invalid_barcode_without_calling_koha()
    {
        var koha = new FakeReservationGateways();
        await using var factory = HostWith(koha);

        using var response = await SetAsideAsync(factory, """{"barcode":"   "}""");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.BadRequest, "reservations.invalid_barcode", "Invalid barcode", "The barcode must have from 1 to 32 characters.");
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Rule_023_11_a_barcode_that_no_copy_has_is_404_copy_not_found()
    {
        var koha = new FakeReservationGateways { FoundCopy = null };
        await using var factory = HostWith(koha);

        using var response = await SetAsideAsync(factory, """{"barcode":"MO-9"}""");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.NotFound, "reservations.copy_not_found", "Copy not found", "No copy has the barcode MO-9.");
        Assert.Equal(0, koha.Writes);
    }

    [Fact]
    public async Task Rule_023_11_a_copy_that_cannot_be_set_aside_is_409_without_a_write()
    {
        var koha = new FakeReservationGateways { TitleReservations = [] };
        await using var factory = HostWith(koha);

        using var response = await SetAsideAsync(factory, """{"barcode":"MO-1012"}""");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.Conflict,
            "reservations.cannot_set_aside",
            "Cannot set aside",
            "The copy MO-1012 cannot be set aside now. The lists below show the current state.");
        Assert.Equal(0, koha.Writes);
    }

    [Fact]
    public async Task Rule_023_9_a_failure_of_koha_before_set_aside_is_masked_and_nothing_is_written()
    {
        var koha = new FakeReservationGateways { ShelfFailure = KohaFailure.Unavailable() };
        await using var factory = HostWith(koha);

        using var response = await SetAsideAsync(factory, """{"barcode":"MO-1012"}""");

        await ProblemAssert.IsMaskedAsync(response, HttpStatusCode.ServiceUnavailable);
        Assert.Equal(0, koha.Writes);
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
        using var toFetch = await client.GetAsync("/api/v1/reservations/to-fetch?page=1&pageSize=20", TestContext.Current.CancellationToken);
        using var copy = new StringContent("""{"barcode":"MO-1012"}""", Encoding.UTF8, "application/json");
        using var setAside = await client.PostAsync("/api/v1/reservations/set-aside", copy, TestContext.Current.CancellationToken);

        Assert.All(
            new[] { listed, placed, cancelled, ready, toFetch, setAside },
            response => Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode));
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
            services.RemoveAll<ITitleShelfGateway>();
            services.RemoveAll<IPlaceReservationGateway>();
            services.RemoveAll<ICancelReservationGateway>();
            services.RemoveAll<IListReadyReservationsGateway>();
            services.RemoveAll<IListReservationsToFetchGateway>();
            services.RemoveAll<ISetAsideCopyGateway>();
            services.AddSingleton<IGetPatronGateway>(koha);
            services.AddSingleton<IListPatronReservationsGateway>(koha);
            services.AddSingleton<ITitleShelfGateway>(koha);
            services.AddSingleton<IPlaceReservationGateway>(koha);
            services.AddSingleton<ICancelReservationGateway>(koha);
            services.AddSingleton<IListReadyReservationsGateway>(koha);
            services.AddSingleton<IListReservationsToFetchGateway>(koha);
            services.AddSingleton<ISetAsideCopyGateway>(koha);
            services.AddStanding(standing ?? new());
        });

    private static Task<HttpResponseMessage> PlaceAsync(ApiTestHostFactory factory, string id, string body)
    {
        var content = new StringContent(body, Encoding.UTF8, "application/json");
        return factory.CreateStaffClient().PostAsync($"/api/v1/patrons/{id}/reservations", content, TestContext.Current.CancellationToken);
    }

    private static Task<HttpResponseMessage> SetAsideAsync(ApiTestHostFactory factory, string body)
    {
        var content = new StringContent(body, Encoding.UTF8, "application/json");
        return factory.CreateStaffClient().PostAsync("/api/v1/reservations/set-aside", content, TestContext.Current.CancellationToken);
    }
}
