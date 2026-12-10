using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Minioasis.Api.Tests.Portraits.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.Portraits.Abstractions;
using Minioasis.Application.Portraits.Outcomes;
using Minioasis.Application.Portraits.Results;
using Minioasis.Application.Portraits.UseCases;
using System.Net;
using System.Text;
using Xunit;

namespace Minioasis.Api.Tests.Portraits.Endpoints;

/// <summary>
/// The four portrait routes of brief 018, part 3, with only the storage gateway replaced: the endpoints, the multipart
/// reader, and the use cases are real (TS-005).
/// </summary>
public sealed class PortraitEndpointsTests
{
    private static readonly byte[] Standard = ImageBodies.WebP(102_400, fill: 1);
    private static readonly byte[] Thumbnail = ImageBodies.WebP(10_240, fill: 2);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Put_stores_both_images_unchanged_and_answers_204_without_a_body()
    {
        var gateway = new FakePortraitStorageGateway();
        await using var factory = HostWith(gateway);

        using var response = await factory.CreateStaffClient().PutAsync(
            "/api/v1/patrons/42/portrait",
            ImageBodies.Multipart(("standard", Standard), ("thumbnail", Thumbnail)),
            Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(Token));
        Assert.Equal(["store standard 42", "store thumbnail 42"], gateway.Calls);
        Assert.Equal(Standard, gateway.StoredImages[0].Content.ToArray());
        Assert.Equal(Thumbnail, gateway.StoredImages[1].Content.ToArray());
    }

    [Fact]
    public async Task Put_accepts_the_parts_in_either_order_and_without_a_file_name_or_content_type()
    {
        var gateway = new FakePortraitStorageGateway();
        await using var factory = HostWith(gateway);
        var body = new MultipartFormDataContent
        {
            { new ByteArrayContent(Thumbnail), "thumbnail" },
            { new ByteArrayContent(Standard), "standard" },
        };

        using var response = await factory.CreateStaffClient().PutAsync("/api/v1/patrons/42/portrait", body, Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(Standard, gateway.StoredImages[0].Content.ToArray());
        Assert.Equal(Thumbnail, gateway.StoredImages[1].Content.ToArray());
    }

    [Theory]
    [InlineData("0")]
    [InlineData("007")]
    [InlineData("abc")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("2147483648")]
    public async Task Rule_1_answers_400_for_an_invalid_identifier_on_every_route_without_calling_the_storage(string id)
    {
        var gateway = new FakePortraitStorageGateway();
        await using var factory = HostWith(gateway);
        var client = factory.CreateStaffClient();

        HttpResponseMessage[] responses =
        [
            await client.PutAsync($"/api/v1/patrons/{id}/portrait", ImageBodies.Multipart(("standard", Standard), ("thumbnail", Thumbnail)), Token),
            await client.GetAsync($"/api/v1/patrons/{id}/portrait/standard", Token),
            await client.GetAsync($"/api/v1/patrons/{id}/portrait/thumbnail", Token),
            await client.DeleteAsync($"/api/v1/patrons/{id}/portrait", Token),
        ];

        foreach (var response in responses)
        {
            using (response)
            {
                await ProblemAssert.HasShapeAsync(
                    response,
                    HttpStatusCode.BadRequest,
                    "portraits.invalid_identifier",
                    "Invalid patron identifier",
                    "The patron identifier must be a valid positive identifier.");
            }
        }

        Assert.Empty(gateway.Calls);
    }

    public static TheoryData<string, Func<HttpContent>> InvalidBodies => new()
    {
        { "JSON", () => new StringContent("""{"standard":"x","thumbnail":"y"}""", Encoding.UTF8, "application/json") },
        { "no body", () => new ByteArrayContent([]) },
        { "only standard", () => ImageBodies.Multipart(("standard", Standard)) },
        { "only thumbnail", () => ImageBodies.Multipart(("thumbnail", Thumbnail)) },
        { "a third part", () => ImageBodies.Multipart(("standard", Standard), ("thumbnail", Thumbnail), ("original", Standard)) },
        { "thumbnail twice", () => ImageBodies.Multipart(("standard", Standard), ("thumbnail", Thumbnail), ("thumbnail", Thumbnail)) },
        { "a name in capitals", () => ImageBodies.Multipart(("standard", Standard), ("Thumbnail", Thumbnail)) },
        { "no boundary", () => ImageBodies.Raw("--edge\n", "multipart/form-data") },
        { "an empty multipart body", () => ImageBodies.Raw("--edge--\n") },
        {
            "a body that ends before its closing boundary",
            () => ImageBodies.Raw("--edge\nContent-Disposition: form-data; name=\"standard\"\n\nRIFF0000WEBP\n--edge\nContent-Disposition: form-data; name=\"thumbnail\"\n\nRIFF0000WEBP")
        },
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task Put_answers_400_invalid_request_for_a_body_without_exactly_the_two_parts(string name, Func<HttpContent> body)
    {
        var gateway = new FakePortraitStorageGateway();
        await using var factory = HostWith(gateway);

        using var response = await factory.CreateStaffClient().PutAsync("/api/v1/patrons/42/portrait", body(), Token);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "portraits.invalid_request",
            "Invalid request",
            "The request must hold the parts standard and thumbnail.");
        Assert.True(gateway.Calls.Count == 0, name);
    }

    public static TheoryData<byte[], byte[]> InvalidPhotos => new()
    {
        { ImageBodies.WebP(102_401), Thumbnail },
        { Standard, ImageBodies.WebP(10_241) },
        { [], Thumbnail },
        { Standard, [] },
        { Encoding.ASCII.GetBytes("GIF89a, not a WebP file"), Thumbnail },
    };

    [Theory]
    [MemberData(nameof(InvalidPhotos))]
    public async Task Rule_2_answers_400_invalid_photo_and_stores_nothing(byte[] standard, byte[] thumbnail)
    {
        var gateway = new FakePortraitStorageGateway();
        await using var factory = HostWith(gateway);

        using var response = await factory.CreateStaffClient().PutAsync(
            "/api/v1/patrons/42/portrait",
            ImageBodies.Multipart(("standard", standard), ("thumbnail", thumbnail)),
            Token);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "portraits.invalid_photo",
            "Invalid photo",
            "The photo must be a WebP image: at most 100 KB for standard and 10 KB for thumbnail.");
        Assert.Empty(gateway.Calls);
    }

    [Theory]
    [InlineData("standard", "read standard 42")]
    [InlineData("thumbnail", "read thumbnail 42")]
    public async Task Rule_4_get_answers_the_stored_bytes_unchanged_as_webp_with_no_store(string size, string call)
    {
        var stored = ImageBodies.WebP(5_000, fill: 7);
        var gateway = new FakePortraitStorageGateway { ReadResult = ReadPortraitGatewayResult.Found(stored) };
        await using var factory = HostWith(gateway);

        using var response = await factory.CreateStaffClient().GetAsync($"/api/v1/patrons/42/portrait/{size}", Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/webp", response.Content.Headers.ContentType?.ToString());
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal(stored, await response.Content.ReadAsByteArrayAsync(Token));
        Assert.Equal([call], gateway.Calls);
    }

    [Theory]
    [InlineData("standard")]
    [InlineData("thumbnail")]
    public async Task Get_answers_404_with_the_patron_number_when_the_patron_has_no_image_of_this_size(string size)
    {
        await using var factory = HostWith(new FakePortraitStorageGateway());

        using var response = await factory.CreateStaffClient().GetAsync($"/api/v1/patrons/2147483647/portrait/{size}", Token);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.NotFound,
            "portraits.not_found",
            "No portrait",
            "Patron 2147483647 has no portrait.");
    }

    [Fact]
    public async Task Rule_4_delete_removes_both_images_and_answers_204_without_a_body()
    {
        var gateway = new FakePortraitStorageGateway();
        await using var factory = HostWith(gateway);

        using var response = await factory.CreateStaffClient().DeleteAsync("/api/v1/patrons/42/portrait", Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(Token));
        Assert.Equal(["delete standard 42", "delete thumbnail 42"], gateway.Calls);
    }

    [Theory]
    [InlineData(PortraitWriteOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(PortraitWriteOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Masks_each_storage_failure_of_a_write_with_its_status(PortraitWriteOutcome outcome, HttpStatusCode status)
    {
        await using var factory = HostWith(new FakePortraitStorageGateway { WriteOutcome = outcome });
        var client = factory.CreateStaffClient();

        using var put = await client.PutAsync(
            "/api/v1/patrons/42/portrait",
            ImageBodies.Multipart(("standard", Standard), ("thumbnail", Thumbnail)),
            Token);
        using var delete = await client.DeleteAsync("/api/v1/patrons/42/portrait", Token);

        await ProblemAssert.IsMaskedAsync(put, status);
        await ProblemAssert.IsMaskedAsync(delete, status);
    }

    [Theory]
    [InlineData(PortraitReadOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(PortraitReadOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Masks_each_storage_failure_of_a_read_with_its_status(PortraitReadOutcome outcome, HttpStatusCode status)
    {
        await using var factory = HostWith(new FakePortraitStorageGateway { ReadResult = ReadPortraitGatewayResult.Failed(outcome) });

        using var standard = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/portrait/standard", Token);
        using var thumbnail = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/portrait/thumbnail", Token);

        await ProblemAssert.IsMaskedAsync(standard, status);
        await ProblemAssert.IsMaskedAsync(thumbnail, status);
    }

    [Fact]
    public async Task Logs_a_storage_failure_with_its_internal_code_and_the_trace_identifier_of_the_response()
    {
        await using var factory = HostWith(new FakePortraitStorageGateway { WriteOutcome = PortraitWriteOutcome.Unavailable });

        using var response = await factory.CreateStaffClient().DeleteAsync("/api/v1/patrons/42/portrait", Token);

        var body = await ProblemAssert.IsMaskedAsync(response, HttpStatusCode.ServiceUnavailable);
        var traceId = body.GetProperty("traceId").GetString();
        Assert.Contains(factory.Logs.Entries, entry =>
            Equals(entry.Values.GetValueOrDefault("ErrorCode"), "portraits.storage_unavailable")
            && Equals(entry.Values.GetValueOrDefault("Operation"), "portraits.delete")
            && Equals(entry.Values.GetValueOrDefault("TraceId"), traceId));
    }

    [Fact]
    public async Task No_log_entry_holds_the_bytes_of_a_portrait_that_failed_to_store()
    {
        var standard = ImageBodies.WebP(64, fill: 0x41);
        await using var factory = HostWith(new FakePortraitStorageGateway { WriteOutcome = PortraitWriteOutcome.Unavailable });

        using var response = await factory.CreateStaffClient().PutAsync(
            "/api/v1/patrons/42/portrait",
            ImageBodies.Multipart(("standard", standard), ("thumbnail", Thumbnail)),
            Token);

        await ProblemAssert.IsMaskedAsync(response, HttpStatusCode.ServiceUnavailable);
        var photoText = Encoding.ASCII.GetString(standard[12..]);
        Assert.NotEmpty(factory.Logs.Entries);
        Assert.All(factory.Logs.Entries, entry =>
        {
            Assert.DoesNotContain(photoText, entry.Message, StringComparison.Ordinal);
            Assert.All(entry.Values.Values, value =>
                Assert.DoesNotContain(photoText, Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty, StringComparison.Ordinal));
        });
    }

    [Fact]
    public async Task The_unmodified_host_resolves_the_storage_gateway_and_the_three_use_cases()
    {
        await using var factory = new ApiTestHostFactory();
        _ = factory.Server;
        using var scope = factory.Services.CreateScope();

        Assert.Equal("S3PortraitStorageAdapter", scope.ServiceProvider.GetRequiredService<IPortraitStorageGateway>().GetType().Name);
        Assert.Equal("StorePatronPortraitUseCase", scope.ServiceProvider.GetRequiredService<IStorePatronPortraitUseCase>().GetType().Name);
        Assert.Equal("GetPatronPortraitUseCase", scope.ServiceProvider.GetRequiredService<IGetPatronPortraitUseCase>().GetType().Name);
        Assert.Equal("DeletePatronPortraitUseCase", scope.ServiceProvider.GetRequiredService<IDeletePatronPortraitUseCase>().GetType().Name);
    }

    private static ApiTestHostFactory HostWith(IPortraitStorageGateway gateway) =>
        new(services =>
        {
            services.RemoveAll<IPortraitStorageGateway>();
            services.AddSingleton(gateway);
        });
}
