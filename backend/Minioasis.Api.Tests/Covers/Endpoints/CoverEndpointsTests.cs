using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Minioasis.Api.Tests.Covers.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.Covers.Abstractions;
using Minioasis.Application.Covers.Outcomes;
using Minioasis.Application.Covers.Results;
using Minioasis.Application.Covers.UseCases;
using System.Net;
using System.Text;
using Xunit;

namespace Minioasis.Api.Tests.Covers.Endpoints;

/// <summary>
/// The four cover routes of brief 012, part 3, with only the storage gateway replaced: the endpoints, the multipart
/// reader, and the use cases are real (TS-005).
/// </summary>
public sealed class CoverEndpointsTests
{
    private static readonly byte[] Standard = CoverBodies.WebP(204_800, fill: 1);
    private static readonly byte[] Thumbnail = CoverBodies.WebP(20_480, fill: 2);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Put_stores_both_images_unchanged_and_answers_204_without_a_body()
    {
        var gateway = new FakeCoverStorageGateway();
        await using var factory = HostWith(gateway);

        using var response = await factory.CreateStaffClient().PutAsync(
            "/api/v1/titles/42/cover",
            CoverBodies.Multipart(("standard", Standard), ("thumbnail", Thumbnail)),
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
        var gateway = new FakeCoverStorageGateway();
        await using var factory = HostWith(gateway);
        var body = new MultipartFormDataContent
        {
            { new ByteArrayContent(Thumbnail), "thumbnail" },
            { new ByteArrayContent(Standard), "standard" },
        };

        using var response = await factory.CreateStaffClient().PutAsync("/api/v1/titles/42/cover", body, Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(Standard, gateway.StoredImages[0].Content.ToArray());
        Assert.Equal(Thumbnail, gateway.StoredImages[1].Content.ToArray());
    }

    [Theory]
    [InlineData("0")]
    [InlineData("007")]
    [InlineData("abc")]
    [InlineData("-1")]
    [InlineData("2147483648")]
    public async Task Rule_1_answers_400_for_an_invalid_identifier_on_every_route_without_calling_the_storage(string id)
    {
        var gateway = new FakeCoverStorageGateway();
        await using var factory = HostWith(gateway);
        var client = factory.CreateStaffClient();

        HttpResponseMessage[] responses =
        [
            await client.PutAsync($"/api/v1/titles/{id}/cover", CoverBodies.Multipart(("standard", Standard), ("thumbnail", Thumbnail)), Token),
            await client.GetAsync($"/api/v1/titles/{id}/cover/standard", Token),
            await client.GetAsync($"/api/v1/titles/{id}/cover/thumbnail", Token),
            await client.DeleteAsync($"/api/v1/titles/{id}/cover", Token),
        ];

        foreach (var response in responses)
        {
            using (response)
            {
                await ProblemAssert.HasShapeAsync(
                    response,
                    HttpStatusCode.BadRequest,
                    "covers.invalid_identifier",
                    "Invalid title identifier",
                    "The title identifier must be a valid positive identifier.");
            }
        }

        Assert.Empty(gateway.Calls);
    }

    public static TheoryData<string, Func<HttpContent>> InvalidBodies => new()
    {
        { "JSON", () => new StringContent("""{"standard":"x","thumbnail":"y"}""", Encoding.UTF8, "application/json") },
        { "no body", () => new ByteArrayContent([]) },
        { "only standard", () => CoverBodies.Multipart(("standard", Standard)) },
        { "only thumbnail", () => CoverBodies.Multipart(("thumbnail", Thumbnail)) },
        { "a third part", () => CoverBodies.Multipart(("standard", Standard), ("thumbnail", Thumbnail), ("original", Standard)) },
        { "standard twice", () => CoverBodies.Multipart(("standard", Standard), ("standard", Standard), ("thumbnail", Thumbnail)) },
        { "a name in capitals", () => CoverBodies.Multipart(("Standard", Standard), ("thumbnail", Thumbnail)) },
        { "no boundary", () => CoverBodies.Raw("--edge\n", "multipart/form-data") },
        { "an empty multipart body", () => CoverBodies.Raw("--edge--\n") },
        {
            "a part without a name",
            () => CoverBodies.Raw("--edge\nContent-Disposition: form-data\n\nRIFF0000WEBP\n--edge\nContent-Disposition: form-data; name=\"thumbnail\"\n\nRIFF0000WEBP\n--edge--\n")
        },
        {
            "a body that ends before its closing boundary",
            () => CoverBodies.Raw("--edge\nContent-Disposition: form-data; name=\"standard\"\n\nRIFF0000WEBP\n--edge\nContent-Disposition: form-data; name=\"thumbnail\"\n\nRIFF0000WEBP")
        },
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task Put_answers_400_invalid_request_for_a_body_without_exactly_the_two_parts(string name, Func<HttpContent> body)
    {
        var gateway = new FakeCoverStorageGateway();
        await using var factory = HostWith(gateway);

        using var response = await factory.CreateStaffClient().PutAsync("/api/v1/titles/42/cover", body(), Token);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "covers.invalid_request",
            "Invalid request",
            "The request must hold the parts standard and thumbnail.");
        Assert.True(gateway.Calls.Count == 0, name);
    }

    public static TheoryData<byte[], byte[]> InvalidPhotos => new()
    {
        { CoverBodies.WebP(204_801), Thumbnail },
        { Standard, CoverBodies.WebP(20_481) },
        { [], Thumbnail },
        { Standard, [] },
        { Encoding.ASCII.GetBytes("GIF89a, not a WebP file"), Thumbnail },
    };

    [Theory]
    [MemberData(nameof(InvalidPhotos))]
    public async Task Rule_2_answers_400_invalid_photo_and_stores_nothing(byte[] standard, byte[] thumbnail)
    {
        var gateway = new FakeCoverStorageGateway();
        await using var factory = HostWith(gateway);

        using var response = await factory.CreateStaffClient().PutAsync(
            "/api/v1/titles/42/cover",
            CoverBodies.Multipart(("standard", standard), ("thumbnail", thumbnail)),
            Token);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "covers.invalid_photo",
            "Invalid photo",
            "The photo must be a WebP image: at most 200 KB for standard and 20 KB for thumbnail.");
        Assert.Empty(gateway.Calls);
    }

    [Theory]
    [InlineData("standard", "read standard 42")]
    [InlineData("thumbnail", "read thumbnail 42")]
    public async Task Rule_5_get_answers_the_stored_bytes_unchanged_as_webp_with_no_store(string size, string call)
    {
        var stored = CoverBodies.WebP(5_000, fill: 7);
        var gateway = new FakeCoverStorageGateway { ReadResult = ReadCoverGatewayResult.Found(stored) };
        await using var factory = HostWith(gateway);

        using var response = await factory.CreateStaffClient().GetAsync($"/api/v1/titles/42/cover/{size}", Token);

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
    public async Task Get_answers_404_with_the_title_number_when_the_title_has_no_image_of_this_size(string size)
    {
        await using var factory = HostWith(new FakeCoverStorageGateway());

        using var response = await factory.CreateStaffClient().GetAsync($"/api/v1/titles/2147483647/cover/{size}", Token);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.NotFound,
            "covers.not_found",
            "No cover photo",
            "Title 2147483647 has no cover photo.");
    }

    [Fact]
    public async Task Rule_4_delete_removes_both_images_and_answers_204_without_a_body()
    {
        var gateway = new FakeCoverStorageGateway();
        await using var factory = HostWith(gateway);

        using var response = await factory.CreateStaffClient().DeleteAsync("/api/v1/titles/42/cover", Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(Token));
        Assert.Equal(["delete standard 42", "delete thumbnail 42"], gateway.Calls);
    }

    [Theory]
    [InlineData(CoverWriteOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(CoverWriteOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Masks_each_storage_failure_of_a_write_with_its_status(CoverWriteOutcome outcome, HttpStatusCode status)
    {
        await using var factory = HostWith(new FakeCoverStorageGateway { WriteOutcome = outcome });
        var client = factory.CreateStaffClient();

        using var put = await client.PutAsync(
            "/api/v1/titles/42/cover",
            CoverBodies.Multipart(("standard", Standard), ("thumbnail", Thumbnail)),
            Token);
        using var delete = await client.DeleteAsync("/api/v1/titles/42/cover", Token);

        await ProblemAssert.IsMaskedAsync(put, status);
        await ProblemAssert.IsMaskedAsync(delete, status);
    }

    [Theory]
    [InlineData(CoverReadOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(CoverReadOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Masks_each_storage_failure_of_a_read_with_its_status_and_without_no_store(
        CoverReadOutcome outcome,
        HttpStatusCode status)
    {
        await using var factory = HostWith(new FakeCoverStorageGateway { ReadResult = ReadCoverGatewayResult.Failed(outcome) });

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/titles/42/cover/thumbnail", Token);

        await ProblemAssert.IsMaskedAsync(response, status);
    }

    [Fact]
    public async Task Logs_a_storage_failure_with_its_internal_code_and_the_trace_identifier_of_the_response()
    {
        await using var factory = HostWith(new FakeCoverStorageGateway { WriteOutcome = CoverWriteOutcome.Unavailable });

        using var response = await factory.CreateStaffClient().DeleteAsync("/api/v1/titles/42/cover", Token);

        var body = await ProblemAssert.IsMaskedAsync(response, HttpStatusCode.ServiceUnavailable);
        var traceId = body.GetProperty("traceId").GetString();
        Assert.Contains(factory.Logs.Entries, entry =>
            Equals(entry.Values.GetValueOrDefault("ErrorCode"), "covers.storage_unavailable")
            && Equals(entry.Values.GetValueOrDefault("Operation"), "covers.delete")
            && Equals(entry.Values.GetValueOrDefault("TraceId"), traceId));
    }

    [Fact]
    public async Task The_unmodified_host_resolves_the_storage_gateway_and_the_three_use_cases()
    {
        await using var factory = new ApiTestHostFactory();
        _ = factory.Server;
        using var scope = factory.Services.CreateScope();

        Assert.Equal("S3CoverStorageAdapter", scope.ServiceProvider.GetRequiredService<ICoverStorageGateway>().GetType().Name);
        Assert.Equal("StoreTitleCoverUseCase", scope.ServiceProvider.GetRequiredService<IStoreTitleCoverUseCase>().GetType().Name);
        Assert.Equal("GetTitleCoverUseCase", scope.ServiceProvider.GetRequiredService<IGetTitleCoverUseCase>().GetType().Name);
        Assert.Equal("DeleteTitleCoverUseCase", scope.ServiceProvider.GetRequiredService<IDeleteTitleCoverUseCase>().GetType().Name);
    }

    private static ApiTestHostFactory HostWith(ICoverStorageGateway gateway) =>
        new(services =>
        {
            services.RemoveAll<ICoverStorageGateway>();
            services.AddSingleton(gateway);
        });
}
