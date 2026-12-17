using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Titles.Requests;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Minioasis.Api.Shared.Requests;

/// <summary>
/// How ASP.NET binds every JSON request body into its endpoint's record. A property name is compared exactly, a number
/// must be a JSON number, and a property that the contract does not name is ignored, except in <c>advanced</c> of a
/// search, which brief 025, part 3, closes. A body that is missing, is not JSON, is not a JSON object, or holds a value
/// of the wrong JSON type throws <see cref="BadHttpRequestException"/>, which
/// <see cref="Errors.UnhandledExceptionHandler"/> answers with <c>invalid_request</c>. A field that is missing or null
/// is <c>null</c>, and Application checks it (CD-002).
/// </summary>
internal static class JsonRequestBodyExtensions
{
    public static IServiceCollection AddJsonRequestBodies(this IServiceCollection services)
    {
        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
        services.ConfigureHttpJsonOptions(options =>
        {
            var serializer = options.SerializerOptions;
            serializer.PropertyNameCaseInsensitive = false;
            serializer.NumberHandling = JsonNumberHandling.Strict;
            serializer.TypeInfoResolver = (serializer.TypeInfoResolver ?? new DefaultJsonTypeInfoResolver())
                .WithAddedModifier(RefuseUnknownAdvancedFields);
        });
        return services;
    }

    private static void RefuseUnknownAdvancedFields(JsonTypeInfo type)
    {
        if (type.Type == typeof(PatronAdvancedSearchRequest) || type.Type == typeof(TitleAdvancedSearchRequest))
        {
            type.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
        }
    }
}
