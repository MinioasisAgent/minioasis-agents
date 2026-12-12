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
/// Adds a patron (brief 003, part 3): checks every field, then the patron type and the group against Koha's lists,
/// creates the patron, and records the payment of the enrolment fee when the patron type has one.
/// </summary>
internal sealed class AddPatronUseCase(
    IListPatronCategoriesGateway categories,
    IListPatronGroupsGateway groups,
    IAddPatronGateway patrons) : IAddPatronUseCase
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<AddPatronResponse>> ExecuteAsync(
        AddPatronRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!NewPatron.TryCreate(request, out var patron, out var invalid))
        {
            return Failure(invalid);
        }

        var categoryList = await categories.ListPatronCategoriesAsync(cancellationToken);
        if (!categoryList.IsListed)
        {
            return Failure(ListRules.ErrorOf(categoryList.Outcome));
        }

        var patronType = PatronListRules.PatronTypes(categoryList.Entries)
            .FirstOrDefault(category => string.Equals(category.Code, patron.PatronTypeId, StringComparison.Ordinal));
        if (patronType is null)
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

        var created = await patrons.AddPatronAsync(patron, cancellationToken);
        if (!created.IsAdded)
        {
            return Failure(ErrorOf(created.Outcome));
        }

        var payment = patronType.EnrolmentFee > 0
            ? await patrons.RecordEnrolmentFeePaymentAsync(created.Patron.Id, patronType.EnrolmentFee, cancellationToken)
            : EnrolmentFeePayment.None;

        return ApplicationResult<AddPatronResponse>.Success(new AddPatronResponse(
            created.Patron.Id.ToString(),
            created.Patron.CardNumber,
            created.Patron.FirstName,
            created.Patron.LastName,
            patronType.EnrolmentFee,
            payment));
    }

    private static ApplicationErrorDefinition ErrorOf(AddPatronOutcome outcome) => outcome switch
    {
        AddPatronOutcome.IcAlreadyRegistered => PatronErrorDefinitions.IcAlreadyRegistered,
        AddPatronOutcome.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
        AddPatronOutcome.InvalidResponse => KohaErrorDefinitions.InvalidResponse,
        AddPatronOutcome.Unavailable => KohaErrorDefinitions.Unavailable,
        _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {outcome}."),
    };

    private static ApplicationResult<AddPatronResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<AddPatronResponse>.Failure(new ApplicationError(definition, PatronOperationNames.Add, NoMetadata));
}
