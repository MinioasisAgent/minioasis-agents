namespace Minioasis.Application.Titles.Errors;

/// <summary>
/// The operation names that the log carries with every failure of the title capability (brief 013, part 3).
/// </summary>
public static class TitleOperationNames
{
    public const string ListMaterialTypes = "titles.list_material_types";
    public const string ListLanguages = "titles.list_languages";
    public const string Add = "titles.add";
    public const string ListRecent = "titles.list_recent";
    public const string Get = "titles.get";
    public const string AddCopy = "titles.add_copy";
}
