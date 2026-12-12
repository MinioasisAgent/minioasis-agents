using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// Edits a title (brief 014, <c>updateTitle</c>): checks the number and every field as add title does, reads the two
/// lists and the record, checks the publisher against the publisher list unless the record holds it now (brief 026,
/// rule 5), saves the record with only Minioasis's own fields changed, and then gives every copy whose
/// material type differs the title's material type, one copy after another. Each write is sent one time and never
/// again (rule 8). Saving the same values again completes the copies that a failure left out (rule 4).
/// </summary>
internal sealed class UpdateTitleUseCase(
    IListMaterialTypesGateway materialTypes,
    IListLanguagesGateway languages,
    IFindCatalogueEntryGateway catalogueEntries,
    IUpdateTitleGateway titles) : IUpdateTitleUseCase
{
    public async Task<ApplicationResult<TitleChangedResponse>> ExecuteAsync(
        UpdateTitleRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!TitleId.TryCreate(request.Id, out var titleId))
        {
            return Failure(TitleErrorDefinitions.InvalidIdentifier);
        }

        // Rule 2: a binding that is not in the list is still accepted when the record holds it now. Only the record can
        // show that, so this one refusal waits for the record. The binding is the last field checked, so every other
        // field has passed when it is the refusal.
        if (!NewTitle.TryCreate(request.Fields, out var title, out var invalid)
            && invalid != TitleErrorDefinitions.InvalidBinding)
        {
            return Failure(invalid);
        }

        var materialTypeList = await materialTypes.ListMaterialTypesAsync(cancellationToken);
        if (!materialTypeList.IsListed)
        {
            return Failure(ListRules.ErrorOf(materialTypeList.Outcome));
        }

        var languageList = await languages.ListLanguagesAsync(cancellationToken);
        if (!languageList.IsListed)
        {
            return Failure(ListRules.ErrorOf(languageList.Outcome));
        }

        var read = await titles.ReadTitleRecordAsync(titleId, cancellationToken);
        if (!read.IsFound)
        {
            return read.Outcome == GetTitleOutcome.NotFound
                ? Failure(TitleErrorDefinitions.NotFound, TitleRules.IdentifierMetadata(titleId))
                : Failure(ErrorOf(read.Outcome));
        }

        var current = read.Record.Fields;
        if (title is null && !NewTitle.TryCreate(request.Fields, current.Binding, out title, out invalid))
        {
            return Failure(invalid);
        }

        if (!IsListedOrKept(materialTypeList.Entries, title.MaterialTypeId, current.MaterialTypeId))
        {
            return Failure(TitleErrorDefinitions.InvalidMaterialType);
        }

        if (title.LanguageId is not null && !IsListedOrKept(languageList.Entries, title.LanguageId, current.LanguageId))
        {
            return Failure(TitleErrorDefinitions.InvalidLanguage);
        }

        // Brief 026, rule 5: the publisher that the record holds now is kept as it is, so the list is read only for
        // another publisher.
        if (title.Publisher is not null && TitleRules.IsHeld(title.Publisher, current.Publisher))
        {
            title = title.WithPublisher(current.Publisher!.Trim());
        }
        else if (title.Publisher is not null)
        {
            var publisher = await TitleRules.ListedNameAsync(
                catalogueEntries,
                CatalogueList.Publishers,
                title.Publisher,
                TitleErrorDefinitions.InvalidPublisher,
                cancellationToken);
            if (!publisher.IsListed)
            {
                return Failure(publisher.Error);
            }

            title = title.WithPublisher(publisher.Name);
        }

        var saved = await titles.UpdateTitleAsync(titleId, read.Record, title, cancellationToken);
        if (saved != UpdateTitleOutcome.Updated)
        {
            return Failure(ErrorOf(saved));
        }

        var copies = await titles.ListCopyMaterialTypesAsync(titleId, cancellationToken);
        if (!copies.IsListed)
        {
            return Failure(ListRules.ErrorOf(copies.Outcome));
        }

        // Rule 4: a failure stops the copies that remain. Saving again sets them, because every copy that differs is
        // set, not only after a change of material type.
        foreach (var copy in copies.Entries
            .Where(copy => !string.Equals(copy.MaterialTypeId, title.MaterialTypeId, StringComparison.Ordinal))
            .OrderBy(copy => copy.CopyId))
        {
            var set = await titles.SetCopyMaterialTypeAsync(titleId, copy.CopyId, title.MaterialTypeId, cancellationToken);
            if (set != UpdateTitleOutcome.Updated)
            {
                return Failure(ErrorOf(set));
            }
        }

        return ApplicationResult<TitleChangedResponse>.Success(new TitleChangedResponse(titleId.ToString()));
    }

    /// <summary>
    /// The code is in the list, or it is the value that the record holds now (rule 2). Both comparisons are exact, as in
    /// add title (brief 013, rule 5), except that the held value is trimmed as the code is, so that a value from the data
    /// migration with outer white space can be saved; the trimmed value is written.
    /// </summary>
    private static bool IsListedOrKept(IEnumerable<CatalogueValue> values, string code, string? kept) =>
        string.Equals(code, kept?.Trim(), StringComparison.Ordinal)
        || values.Any(value => string.Equals(value.Code, code, StringComparison.Ordinal));

    private static ApplicationErrorDefinition ErrorOf(GetTitleOutcome outcome) => outcome switch
    {
        GetTitleOutcome.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
        GetTitleOutcome.InvalidResponse => KohaErrorDefinitions.InvalidResponse,
        GetTitleOutcome.Unavailable => KohaErrorDefinitions.Unavailable,
        _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {outcome}."),
    };

    private static ApplicationErrorDefinition ErrorOf(UpdateTitleOutcome outcome) => outcome switch
    {
        UpdateTitleOutcome.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
        UpdateTitleOutcome.InvalidResponse => KohaErrorDefinitions.InvalidResponse,
        UpdateTitleOutcome.Unavailable => KohaErrorDefinitions.Unavailable,
        _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {outcome}."),
    };

    private static ApplicationResult<TitleChangedResponse> Failure(ApplicationErrorDefinition definition) =>
        Failure(definition, TitleRules.NoMetadata);

    private static ApplicationResult<TitleChangedResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<TitleChangedResponse>.Failure(new ApplicationError(definition, TitleOperationNames.Update, metadata));
}
