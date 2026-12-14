using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Errors;
using Minioasis.Application.Reservations.Outcomes;
using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Reservations.UseCases;

/// <summary>
/// Lists a patron's current reservations, oldest first (brief 023, part 2, step 1; part 3, rule 8). When Koha's read
/// fails, nothing is returned in part.
/// </summary>
public sealed class ListPatronReservationsUseCase(IListPatronReservationsGateway gateway) : IUseCase<ListPatronReservationsRequest, PatronReservationsResponse>
{
    public async Task<ApplicationResult<PatronReservationsResponse>> ExecuteAsync(
        ListPatronReservationsRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier, ReservationRules.NoMetadata);
        }

        var result = await gateway.ListPatronReservationsAsync(patronId, cancellationToken);
        if (result.IsListed)
        {
            return ApplicationResult<PatronReservationsResponse>.Success(new PatronReservationsResponse(
                [.. ReservationRules.Ordered(result.Reservations).Select(reservation => ReservationRules.ToResponse(reservation))]));
        }

        return result.Outcome switch
        {
            ListPatronReservationsOutcome.PatronNotFound => Failure(PatronErrorDefinitions.NotFound, ReservationRules.PatronMetadata(patronId)),
            ListPatronReservationsOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed, ReservationRules.NoMetadata),
            ListPatronReservationsOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse, ReservationRules.NoMetadata),
            ListPatronReservationsOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable, ReservationRules.NoMetadata),
            _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {result.Outcome}."),
        };
    }

    private static ApplicationResult<PatronReservationsResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<PatronReservationsResponse>.Failure(new ApplicationError(definition, ReservationOperationNames.List, metadata));
}
