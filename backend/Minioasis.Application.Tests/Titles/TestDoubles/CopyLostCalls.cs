using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using Xunit;

namespace Minioasis.Application.Tests.Titles.TestDoubles;

/// <summary>
/// Marks a copy as lost or as found through the real use cases and their shared steps, with Koha replaced, and checks
/// a failed answer. The tests of both use cases and of their shared steps use it.
/// </summary>
internal static class CopyLostCalls
{
    /// <summary>The status codes of a comma-separated list; an empty list has none.</summary>
    public static string[] Codes(string status) => status.Length == 0 ? [] : status.Split(',');

    public static Task<ApplicationResult<CopyChangedResponse>> LostAsync(FakeCopyLostGateway koha, string id, string copyId) =>
        new MarkCopyLostUseCase(new CopyLostStatusChange(koha))
            .ExecuteAsync(new MarkCopyLostRequest(id, copyId), TestContext.Current.CancellationToken);

    public static Task<ApplicationResult<CopyChangedResponse>> FoundAsync(FakeCopyLostGateway koha, string id, string copyId) =>
        new MarkCopyFoundUseCase(new CopyLostStatusChange(koha))
            .ExecuteAsync(new MarkCopyFoundRequest(id, copyId), TestContext.Current.CancellationToken);

    public static void AssertError(ApplicationResult<CopyChangedResponse> result, string code, string operation)
    {
        Assert.False(result.IsSuccess);
        Assert.Equal(code, result.Error.Definition.Code);
        Assert.Equal(operation, result.Error.Operation);
    }
}
