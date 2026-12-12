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
/// languages, for the names of the title's material type and language (rule 8). Each copy carries its source (brief
/// 026), its status, and its checkouts; the title carries the time of its last change and the checkouts of its copies
/// together (brief 027, rules 1 to 4).
/// </summary>
internal sealed class GetTitleUseCase(
    IGetTitleGateway titles,
    IListMaterialTypesGateway materialTypes,
    IListLanguagesGateway languages) : IGetTitleUseCase
{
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
            Publisher = title.Publisher,
            Subject = title.Subject,
            Language = title.LanguageId is { } languageId
                ? new LanguageResponse(languageId, NameOf(languageList.Entries, languageId))
                : null,
            Binding = title.Binding,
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
                        copy.Copy.Source,
                        copy.Status,
                        copy.Checkouts.Count,
                        copy.Checkouts.LastDate)),
            ],
        });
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
