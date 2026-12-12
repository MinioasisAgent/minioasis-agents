using System.Text.Json;
using System.Text.Json.Serialization;

namespace Minioasis.Koha.CatalogueLists.Adapters;

/// <summary>
/// The serializer settings of the generated vendors client. <c>backend/nswag.json</c> names
/// <see cref="LeaveOutDefaultValues"/> in the setting <c>jsonSerializerSettingsTransformationMethod</c>, through the
/// variable <c>SerializerOptionsMethod</c>, so that the generated code calls it and <c>Minioasis.Koha/Generated</c>
/// holds only generated code (EX-003).
/// </summary>
internal static class KohaVendorSerializerSettings
{
    /// <summary>
    /// Leaves out every property that holds its default value, so that the generated <c>Vendor</c> type sends only the
    /// name and the type that <see cref="KohaAddCatalogueEntryAdapter"/> sets (brief 026, part 3, "Koha calls").
    /// Without it, the create would also send <c>"id": 0</c> and every other property as <c>null</c>. The setting
    /// changes only what the client writes, not how it reads Koha's answers.
    /// </summary>
    public static JsonSerializerOptions LeaveOutDefaultValues(JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault;
        return options;
    }
}
