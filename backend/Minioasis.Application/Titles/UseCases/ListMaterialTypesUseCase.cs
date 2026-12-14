using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// Lists every material type, ordered by name without regard to letter case, then by code (<c>listMaterialTypes</c>).
/// </summary>
public sealed class ListMaterialTypesUseCase(IListMaterialTypesGateway gateway) : IUseCase<IReadOnlyList<MaterialTypeResponse>>
{
    public async Task<ApplicationResult<IReadOnlyList<MaterialTypeResponse>>> ExecuteAsync(CancellationToken cancellationToken)
    {
        var result = await gateway.ListMaterialTypesAsync(cancellationToken);
        if (!result.IsListed)
        {
            return ApplicationResult<IReadOnlyList<MaterialTypeResponse>>.Failure(new ApplicationError(
                ListRules.ErrorOf(result.Outcome),
                TitleOperationNames.ListMaterialTypes,
                TitleRules.NoMetadata));
        }

        return ApplicationResult<IReadOnlyList<MaterialTypeResponse>>.Success(
            TitleRules.Ordered(result.Entries, (code, name) => new MaterialTypeResponse(code, name)));
    }
}
