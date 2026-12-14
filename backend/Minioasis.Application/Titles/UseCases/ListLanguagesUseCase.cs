using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// Lists every language, ordered by name without regard to letter case, then by code (<c>listLanguages</c>).
/// </summary>
public sealed class ListLanguagesUseCase(IListLanguagesGateway gateway) : IUseCase<IReadOnlyList<LanguageResponse>>
{
    public async Task<ApplicationResult<IReadOnlyList<LanguageResponse>>> ExecuteAsync(CancellationToken cancellationToken)
    {
        var result = await gateway.ListLanguagesAsync(cancellationToken);
        if (!result.IsListed)
        {
            return ApplicationResult<IReadOnlyList<LanguageResponse>>.Failure(new ApplicationError(
                ListRules.ErrorOf(result.Outcome),
                TitleOperationNames.ListLanguages,
                TitleRules.NoMetadata));
        }

        return ApplicationResult<IReadOnlyList<LanguageResponse>>.Success(
            TitleRules.Ordered(result.Entries, (code, name) => new LanguageResponse(code, name)));
    }
}
