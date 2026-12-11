using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// Builds the failure of a fines operation. "Patron not found" names the patron number in its detail (brief 003,
/// part 3); an error with a placeholder gets its value from the caller.
/// </summary>
internal static class FinesFailure
{
    public static ApplicationResult<TResponse> Of<TResponse>(
        ApplicationErrorDefinition definition,
        string operation,
        PatronId? patronId = null,
        string? amount = null)
        where TResponse : class
    {
        var metadata = new Dictionary<string, string>();
        if (definition == PatronErrorDefinitions.NotFound && patronId is not null)
        {
            metadata["id"] = patronId.ToString();
        }

        if (amount is not null)
        {
            metadata["amount"] = amount;
        }

        return ApplicationResult<TResponse>.Failure(new ApplicationError(definition, operation, metadata));
    }
}
