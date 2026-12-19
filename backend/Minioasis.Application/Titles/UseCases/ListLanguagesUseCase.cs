using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Abstractions;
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
        return ApplicationResult<IReadOnlyList<LanguageResponse>>.Success(
            TitleRules.Ordered(result, (code, name) => new LanguageResponse(code, name)));
    }
}
