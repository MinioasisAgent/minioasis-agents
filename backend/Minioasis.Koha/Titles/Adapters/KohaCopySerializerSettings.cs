using System.Text.Json;
using System.Text.Json.Serialization;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// The serializer settings of the generated biblios client. <c>backend/nswag.json</c> names
/// <see cref="LeaveOutDefaultValues"/> in the setting <c>jsonSerializerSettingsTransformationMethod</c>, through the
/// variable <c>SerializerOptionsMethod</c>, so that the generated code calls it and <c>Minioasis.Koha/Generated</c>
/// holds only generated code (EX-003).
/// </summary>
internal static class KohaCopySerializerSettings
{
    /// <summary>
    /// Leaves out every property that holds its default value, so that the generated <c>Item</c> type sends only the
    /// properties that <see cref="KohaAddCopyAdapter"/> sets (brief 013, part 3, "Koha calls"). Without it, the create
    /// would also send, for example, <c>"item_id": 0</c> and <c>"damaged_status": 0</c>. A shelf mark that is absent is
    /// therefore left out rather than sent as <c>null</c>; Koha stores no call number in both cases. The setting
    /// changes only what the client writes, not how it reads Koha's answers.
    /// </summary>
    public static JsonSerializerOptions LeaveOutDefaultValues(JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault;
        return options;
    }
}
