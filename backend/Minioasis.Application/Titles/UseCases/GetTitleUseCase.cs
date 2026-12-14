using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using System.Globalization;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// Gets a title and its copies (brief 013, <c>getTitle</c>): the record and its copies, then the material types and the
/// languages, for the names of the title's material type and languages (rule 8), then, with one read, the entries
/// whose numbers the title and its copies hold, for the names of its publisher, series, tags, and sources (brief 032,
/// rule 5). Each copy carries its source, its price, its status, and its checkouts; the title carries the time of its last change and the checkouts of
/// its copies together (brief 027, rules 1 to 4). A copy on loan that counts as lost has <c>lost</c> at the end of its
/// status (brief 031, rule 5).
/// </summary>
public sealed class GetTitleUseCase(
    IGetTitleGateway titles,
    IListMaterialTypesGateway materialTypes,
    IListLanguagesGateway languages,
    IReadCatalogueEntriesGateway catalogueEntries,
    IGetPatronGateway patrons,
    LateLoanEstimator estimator,
    TimeProvider timeProvider) : IUseCase<GetTitleRequest, TitleResponse>
{
    /// <summary>The status code that Koha gives a lost item, and that a copy which counts as lost gets (brief 031, rule 5).</summary>
    private const string LostStatus = "lost";

    public async Task<ApplicationResult<TitleResponse>> ExecuteAsync(GetTitleRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!TitleId.TryCreate(request.Id, out var titleId))
        {
            return Failure(TitleErrorDefinitions.InvalidIdentifier, TitleRules.NoMetadata);
        }

        var found = await titles.GetTitleAsync(titleId, cancellationToken);
        if (!found.IsFound)
        {
            return found.Outcome == GetTitleOutcome.NotFound
                ? Failure(TitleErrorDefinitions.NotFound, TitleRules.IdentifierMetadata(titleId))
                : Failure(ErrorOf(found.Outcome), TitleRules.NoMetadata);
        }

        var materialTypeList = await materialTypes.ListMaterialTypesAsync(cancellationToken);
        if (!materialTypeList.IsListed)
        {
            return Failure(ListRules.ErrorOf(materialTypeList.Outcome), TitleRules.NoMetadata);
        }

        var languageList = await languages.ListLanguagesAsync(cancellationToken);
        if (!languageList.IsListed)
        {
            return Failure(ListRules.ErrorOf(languageList.Outcome), TitleRules.NoMetadata);
        }

        var title = found.Title;
        var (entries, entriesError) = await TitleRules.ReadCatalogueEntriesAsync(
            catalogueEntries,
            [title.Publisher, title.Series, .. title.Tags, .. found.Copies.Select(copy => copy.Copy.Source)],
            cancellationToken);
        if (entries is null)
        {
            return Failure(entriesError!, TitleRules.NoMetadata);
        }

        var (lost, lostError) = await LostCopiesAsync(found.Copies, cancellationToken);
        if (lostError is not null)
        {
            return Failure(lostError, TitleRules.NoMetadata);
        }

        var checkouts = CheckoutSummary.OfTitle(found.Copies.Select(copy => copy.Checkouts));
        return ApplicationResult<TitleResponse>.Success(new TitleResponse
        {
            Id = titleId.ToString(),
            Title = title.Title,
            MaterialType = title.MaterialTypeId is { } materialTypeId
                ? new MaterialTypeResponse(materialTypeId, NameOf(materialTypeList.Entries, materialTypeId))
                : null,
            Isbn = title.Isbn,
            ClassMark = title.ClassMark,
            Author = title.Author,
            Publisher = title.Publisher is { } publisher
                ? TitleRules.ListValueOf(entries, CatalogueList.Publishers, publisher)
                : null,
            Series = title.Series is { } series ? TitleRules.ListValueOf(entries, CatalogueList.Series, series) : null,
            Subject = title.Subject,
            Languages =
            [
                .. title.LanguageIds.Select(languageId => new LanguageResponse(languageId, NameOf(languageList.Entries, languageId))),
            ],
            Tags = [.. title.Tags.Select(tag => TitleRules.ListValueOf(entries, CatalogueList.Tags, tag))],
            Binding = title.Binding,
            DateAdded = found.DateAdded,
            LastModified = found.LastModified,
            CheckoutCount = checkouts.Count,
            LastCheckout = checkouts.LastDate,
            Copies =
            [
                .. found.Copies
                    .OrderBy(copy => copy.Copy.Id)
                    .Select(copy => new CopyResponse(
                        copy.Copy.Id.ToString(CultureInfo.InvariantCulture),
                        copy.Copy.Barcode,
                        copy.Copy.ShelfMark,
                        copy.Copy.Source is { } source
                            ? TitleRules.ListValueOf(entries, CatalogueList.Sources, source)
                            : null,
                        copy.Copy.Price,
                        lost!.Contains(copy.Copy.Id) && !copy.Status.Contains(LostStatus) ? [.. copy.Status, LostStatus] : copy.Status,
                        copy.Checkouts.Count,
                        copy.Checkouts.LastDate,
                        copy.DateAdded,
                        copy.LastModified)),
            ],
        });
    }

    /// <summary>
    /// The numbers of the copies on loan that count as lost (brief 031, rule 5). Only a late copy with a price can
    /// count, and only for those are the patron's category and the estimate's reads made, once for each category. No
    /// patron data leaves this method.
    /// </summary>
    private async Task<(HashSet<int>? Lost, ApplicationErrorDefinition? Error)> LostCopiesAsync(
        IReadOnlyList<CopyWithCirculation> copies,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        List<(StoredCopy Copy, CopyLoan Loan)> candidates =
        [
            .. copies
                .Where(copy => copy.Loan is { } loan && copy.Copy.Price > 0 && FineEstimateRules.IsLate(loan.DueAt, now))
                .Select(copy => (copy.Copy, copy.Loan!)),
        ];

        var categories = new Dictionary<PatronId, string>();
        foreach (var patronId in candidates.Select(candidate => candidate.Loan.PatronId).Distinct())
        {
            var patron = await patrons.GetPatronAsync(patronId, cancellationToken);
            if (!patron.IsFound)
            {
                return (null, patron.Outcome switch
                {
                    // Koha keeps the patron of a current loan, so a patron that is not found is a broken answer.
                    GetPatronOutcome.NotFound or GetPatronOutcome.InvalidResponse => KohaErrorDefinitions.InvalidResponse,
                    GetPatronOutcome.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
                    GetPatronOutcome.Unavailable => KohaErrorDefinitions.Unavailable,
                    _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {patron.Outcome}."),
                });
            }

            if (patron.Patron.PatronTypeId is not { } category)
            {
                return (null, KohaErrorDefinitions.InvalidResponse);
            }

            categories[patronId] = category;
        }

        var lost = new HashSet<int>();
        foreach (var group in candidates.GroupBy(candidate => categories[candidate.Loan.PatronId], StringComparer.Ordinal))
        {
            List<(StoredCopy Copy, CopyLoan Loan)> loans = [.. group];
            var (estimates, error) = await estimator.EstimateAsync(
                group.Key,
                [.. loans.Select(candidate => new LateLoan(candidate.Loan.DueAt, candidate.Copy.Price))],
                now,
                cancellationToken);
            if (error is not null)
            {
                return (null, error);
            }

            lost.UnionWith(loans.Zip(estimates!).Where(pair => pair.Second.CountsAsLost).Select(pair => pair.First.Copy.Id));
        }

        return (lost, null);
    }

    /// <summary>
    /// The name of the entry with exactly this code. An entry without a description, and a code that the list does
    /// not hold, have the code as their name.
    /// </summary>
    private static string NameOf(IEnumerable<CatalogueValue> values, string code) =>
        ListRules.NameOrCode(
            values.FirstOrDefault(value => string.Equals(value.Code, code, StringComparison.Ordinal))?.Description,
            code);

    private static ApplicationErrorDefinition ErrorOf(GetTitleOutcome outcome) => outcome switch
    {
        GetTitleOutcome.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
        GetTitleOutcome.InvalidResponse => KohaErrorDefinitions.InvalidResponse,
        GetTitleOutcome.Unavailable => KohaErrorDefinitions.Unavailable,
        _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {outcome}."),
    };

    private static ApplicationResult<TitleResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<TitleResponse>.Failure(new ApplicationError(definition, TitleOperationNames.Get, metadata));
}
