using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// Lists the three languages that Minioasis holds, in their order, without a call to Koha (<c>listLanguages</c>; brief
/// 050, rule 1).
/// </summary>
public sealed class ListLanguagesUseCase : IUseCase<IReadOnlyList<LanguageResponse>>
{
    public Task<ApplicationResult<IReadOnlyList<LanguageResponse>>> ExecuteAsync(CancellationToken cancellationToken) =>
        Task.FromResult(ApplicationResult<IReadOnlyList<LanguageResponse>>.Success(
            [.. TitleLanguage.All.Select(language => new LanguageResponse(language.Code, language.Name))]));
}
