using Minioasis.Api.Shared.Errors;
using System.Reflection;
using Xunit;

namespace Minioasis.Api.Tests.Shared.Errors;

public sealed class HttpErrorDefinitionsTests
{
    [Fact]
    public void Api_defines_the_errors_of_http_of_briefs_001_and_002_with_their_statuses()
    {
        Assert.Equal(
            [
                new HttpErrorDefinition("not_found", 404),
                new HttpErrorDefinition("method_not_allowed", 405),
                new HttpErrorDefinition("unauthenticated", 401),
                new HttpErrorDefinition("access_denied", 403),
                new HttpErrorDefinition("request_refused", 403),
            ],
            typeof(HttpErrorDefinitions)
                .GetFields(BindingFlags.Public | BindingFlags.Static)
                .Select(field => (HttpErrorDefinition)field.GetValue(null)!));
    }
}
