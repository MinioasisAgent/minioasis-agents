using Minioasis.Application.Members.Requests;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Members.UseCases;

public interface ISearchMembersUseCase
{
    Task<ApplicationResult<MemberSearchResponse>> ExecuteAsync(SearchMembersRequest request, CancellationToken cancellationToken);
}
