using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using System.Net;
using System.Text;
using Xunit;

namespace Minioasis.Api.Tests.Patrons.Endpoints;

/// <summary>
/// Brief 015, part 3, rule 1: each route that brief 015 renamed answers 404 under its old address, as any unknown
/// route does, and forwards nowhere.
/// </summary>
public sealed class OldRouteTests
{
    [Theory]
    [InlineData("POST", "/api/v1/members")]
    [InlineData("GET", "/api/v1/members/42")]
    [InlineData("PUT", "/api/v1/members/42")]
    [InlineData("POST", "/api/v1/members/search")]
    [InlineData("GET", "/api/v1/members/42/loans")]
    [InlineData("POST", "/api/v1/members/42/loans")]
    [InlineData("GET", "/api/v1/member-types")]
    [InlineData("POST", "/api/v1/member-types")]
    [InlineData("PUT", "/api/v1/member-types/M3/limits")]
    [InlineData("GET", "/api/v1/member-groups")]
    public async Task Rule_015_1_an_old_route_returns_404_not_found(string method, string path)
    {
        await using var factory = new ApiTestHostFactory();
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method is "POST" or "PUT")
        {
            request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        }

        using var response = await factory.CreateStaffClient().SendAsync(request, TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.NotFound,
            "not_found",
            "Not found",
            "The requested resource does not exist.");
    }
}
