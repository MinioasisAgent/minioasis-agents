using Minioasis.Application.Shared.Errors;

namespace Minioasis.Api.Tests.Shared.TestDoubles;

/// <summary>The exception with which a gateway reports that Koha failed.</summary>
internal static class KohaFailure
{
    public static KohaFailedException Unavailable() => new(KohaErrorDefinitions.Unavailable, "Koha could not be reached.");
}
