using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

public interface IListLanguagesUseCase
{
    Task<ApplicationResult<IReadOnlyList<LanguageResponse>>> ExecuteAsync(CancellationToken cancellationToken);
}
