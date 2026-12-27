using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Returns.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using System.Globalization;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// Gets a title and its copies (brief 013, <c>getTitle</c>): the record and its copies, then the material types, for the
/// name of the title's material type (rule 8; the languages are named by brief 050, rule 3), then, with one read, the entries
/// whose numbers the title and its copies hold, for the names of its publisher, series, tags, and sources (brief 032,
/// rule 5). Each copy carries its source, its price, its status, the borrower of its current loan, and its checkouts; the
/// title carries the time of its last change and the checkouts of its copies together (brief 027, rules 1 to 5). A copy on loan that counts as lost has <c>lost</c> at the end of its
/// status (brief 051, rule 4).
/// </summary>
public sealed class GetTitleUseCase(
    IGetTitleGateway titles,
    IListMaterialTypesGateway materialTypes,
    IReadCatalogueEntriesGateway catalogueEntries,
    IGetPatronGateway patrons,
    LostLoanReader lostLoans,
    TimeProvider timeProvider) : IUseCase<GetTitleRequest, TitleResponse>
{
    /// <summary>The status code that Koha gives a lost item, and that a copy which counts as lost gets (brief 051, rule 4).</summary>
    private const string LostStatus = "lost";

    public async Task<ApplicationResult<TitleResponse>> ExecuteAsync(GetTitleRequest request, CancellationToken cancellationToken)
    {
        if (!TitleId.TryCreate(request.Id, out var titleId))
        {
            return Failure(TitleErrorDefinitions.InvalidIdentifier, TitleRules.NoMetadata);
        }

        var found = await titles.GetTitleAsync(titleId, cancellationToken);
        if (found is null)
        {
            return Failure(TitleErrorDefinitions.NotFound, TitleRules.IdentifierMetadata(titleId));
        }

        var materialTypeList = await materialTypes.ListMaterialTypesAsync(cancellationToken);
        var title = found.Title;
        var entries = await TitleRules.ReadCatalogueEntriesAsync(
            catalogueEntries,
            [title.Publisher, title.Series, .. title.Tags, .. found.Copies.Select(copy => copy.Copy.Source)],
            cancellationToken);
        var lost = await LostCopiesAsync(found.Copies, cancellationToken);

        var checkouts = CheckoutSummary.OfTitle(found.Copies.Select(copy => copy.Checkouts));
        return ApplicationResult<TitleResponse>.Success(new TitleResponse
        {
            Id = titleId.ToString(),
            Title = title.Title,
            MaterialType = title.MaterialTypeId is { } materialTypeId
                ? new MaterialTypeResponse(materialTypeId, NameOf(materialTypeList, materialTypeId))
                : null,
            Isbn = title.Isbn,
            Issn = title.Issn,
            ClassMark = title.ClassMark,
            Author = title.Author,
            Publisher = title.Publisher is { } publisher
                ? TitleRules.ListValueOf(entries, CatalogueList.Publishers, publisher)
                : null,
            Series = title.Series is { } series ? TitleRules.ListValueOf(entries, CatalogueList.Series, series) : null,
            Subject = title.Subject,
            Languages =
            [
                .. title.LanguageIds.Select(languageId => new LanguageResponse(languageId, TitleLanguage.NameOf(languageId))),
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
                        lost.Contains(copy.Copy.Id) && !copy.Status.Contains(LostStatus) ? [.. copy.Status, LostStatus] : copy.Status,
                        ReturnRules.ToResponse(copy.Loan?.Borrower),
                        copy.Checkouts.Count,
                        copy.Checkouts.LastDate,
                        copy.DateAdded,
                        copy.LastModified)),
            ],
        });
    }

    /// <summary>
    /// The numbers of the copies on loan that count as lost (brief 051, rule 4). Only an overdue copy can count. For
    /// each patron who has one, the patron's record is read for the patron's type, and the unreturned fines once; the
    /// circulation rules are read once, for the fine cap of the types, when the first such patron has a type. No
    /// patron data leaves this method; the answer's borrowers come from the loans (brief 027, rule 5).
    /// </summary>
    private async Task<HashSet<int>> LostCopiesAsync(
        IReadOnlyList<CopyWithCirculation> copies,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var lost = new HashSet<int>();
        IReadOnlyDictionary<string, decimal>? fineCaps = null;
        foreach (var patron in copies
            .Where(copy => copy.Loan is { } loan && loan.DueAt < now)
            .GroupBy(copy => copy.Loan!.PatronId))
        {
            decimal? fineCap = null;
            if ((await patrons.GetPatronAsync(patron.Key, cancellationToken))?.PatronTypeId is { } typeCode)
            {
                fineCaps ??= await lostLoans.ReadFineCapsAsync(cancellationToken);
                fineCap = fineCaps.TryGetValue(typeCode, out var cap) ? cap : null;
            }

            var lostLoanIds = await lostLoans.ReadAsync(
                patron.Key,
                fineCap,
                [.. patron.Select(copy => (copy.Loan!.LoanId.Value, copy.Copy.Price))],
                cancellationToken);
            lost.UnionWith(patron.Where(copy => lostLoanIds.Contains(copy.Loan!.LoanId.Value)).Select(copy => copy.Copy.Id));
        }

        return lost;
    }

    /// <summary>
    /// The name of the entry with exactly this code. An entry without a description, and a code that the list does
    /// not hold, have the code as their name.
    /// </summary>
    private static string NameOf(IEnumerable<CatalogueValue> values, string code) =>
        ListRules.NameOrCode(
            values.FirstOrDefault(value => string.Equals(value.Code, code, StringComparison.Ordinal))?.Description,
            code);

    private static ApplicationResult<TitleResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<TitleResponse>.Failure(new ApplicationError(definition, metadata));
}
