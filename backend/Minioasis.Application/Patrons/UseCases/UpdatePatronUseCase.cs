using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Patrons.UseCases;

/// <summary>
/// Edits a patron (brief 009, part 3): checks the Koha number and every field as add patron does, then the patron type
/// and the group against Koha's lists, reads the patron, answers "not found" for a patron of a category of the type
/// "Staff", and only then changes the patron.
/// </summary>
internal sealed class UpdatePatronUseCase(
    IListPatronCategoriesGateway categories,
    IListPatronGroupsGateway groups,
    IUpdatePatronGateway patrons) : IUpdatePatronUseCase
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<UpdatePatronResponse>> ExecuteAsync(
        UpdatePatronRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!PatronId.TryCreate(request.Id, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier);
        }

        if (!NewPatron.TryCreate(request.Fields, out var patron, out var invalid))
        {
            return Failure(invalid);
        }

        var categoryList = await categories.ListPatronCategoriesAsync(cancellationToken);
        if (!categoryList.IsListed)
        {
            return Failure(ListRules.ErrorOf(categoryList.Outcome));
        }

        if (!PatronListRules.PatronTypes(categoryList.Entries)
            .Any(category => string.Equals(category.Code, patron.PatronTypeId, StringComparison.Ordinal)))
        {
            return Failure(PatronErrorDefinitions.InvalidPatronType);
        }

        var groupList = await groups.ListPatronGroupsAsync(cancellationToken);
        if (!groupList.IsListed)
        {
            return Failure(ListRules.ErrorOf(groupList.Outcome));
        }

        if (!groupList.Entries.Any(group => string.Equals(group.Code, patron.GroupId, StringComparison.Ordinal)))
        {
            return Failure(PatronErrorDefinitions.InvalidGroup);
        }

        var stored = await patrons.ReadPatronAsync(patronId, cancellationToken);
        if (!stored.IsFound)
        {
            return Failure(ErrorOf(stored.Outcome), patronId);
        }

        // Rule 4: a Koha patron whose category has the type "Staff", such as the service account, is not a library patron.
        if (categoryList.Entries.Any(category =>
            category.IsStaff && string.Equals(category.Code, stored.Patron.CategoryCode, StringComparison.Ordinal)))
        {
            return Failure(PatronErrorDefinitions.NotFound, patronId);
        }

        var updated = await patrons.UpdatePatronAsync(patronId, patron, stored.Patron.LibraryCode, cancellationToken);
        return updated == UpdatePatronOutcome.Updated
            ? ApplicationResult<UpdatePatronResponse>.Success(new UpdatePatronResponse(patronId.ToString()))
            : Failure(ErrorOf(updated), patronId);
    }

    private static ApplicationErrorDefinition ErrorOf(GetPatronOutcome outcome) => outcome switch
    {
        GetPatronOutcome.NotFound => PatronErrorDefinitions.NotFound,
        GetPatronOutcome.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
        GetPatronOutcome.InvalidResponse => KohaErrorDefinitions.InvalidResponse,
        GetPatronOutcome.Unavailable => KohaErrorDefinitions.Unavailable,
        _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {outcome}."),
    };

    private static ApplicationErrorDefinition ErrorOf(UpdatePatronOutcome outcome) => outcome switch
    {
        UpdatePatronOutcome.IcAlreadyRegistered => PatronErrorDefinitions.IcAlreadyRegistered,
        UpdatePatronOutcome.NotFound => PatronErrorDefinitions.NotFound,
        UpdatePatronOutcome.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
        UpdatePatronOutcome.InvalidResponse => KohaErrorDefinitions.InvalidResponse,
        UpdatePatronOutcome.Unavailable => KohaErrorDefinitions.Unavailable,
        _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {outcome}."),
    };

    private static ApplicationResult<UpdatePatronResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<UpdatePatronResponse>.Failure(new ApplicationError(definition, PatronOperationNames.Update, NoMetadata));

    /// <summary>"Not found" names the number in its detail (brief 003, part 3); the other errors carry no metadata.</summary>
    private static ApplicationResult<UpdatePatronResponse> Failure(ApplicationErrorDefinition definition, PatronId patronId) =>
        definition == PatronErrorDefinitions.NotFound
            ? ApplicationResult<UpdatePatronResponse>.Failure(new ApplicationError(
                definition,
                PatronOperationNames.Update,
                new Dictionary<string, string> { ["id"] = patronId.ToString() }))
            : Failure(definition);
}
