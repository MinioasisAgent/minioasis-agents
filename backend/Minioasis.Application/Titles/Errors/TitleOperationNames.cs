namespace Minioasis.Application.Titles.Errors;

/// <summary>
/// The operation names that the log carries with every failure of the title capability (briefs 010, 013, 014, and 031, part 3).
/// </summary>
public static class TitleOperationNames
{
    public const string ListMaterialTypes = "titles.list_material_types";
    public const string ListLanguages = "titles.list_languages";
    public const string Add = "titles.add";
    public const string Search = "titles.search";
    public const string Get = "titles.get";
    public const string AddCopy = "titles.add_copy";
    public const string Update = "titles.update";
    public const string Delete = "titles.delete";
    public const string UpdateCopy = "titles.update_copy";
    public const string DeleteCopy = "titles.delete_copy";
    public const string MarkCopyLost = "titles.mark_copy_lost";
    public const string MarkCopyFound = "titles.mark_copy_found";
}
