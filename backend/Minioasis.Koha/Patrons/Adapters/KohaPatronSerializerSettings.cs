using System.Text.Json;
using System.Text.Json.Serialization;

namespace Minioasis.Koha.Patrons.Adapters;

/// <summary>
/// The serializer settings of the generated patrons client (brief 003, part 7, "The create request" and "The payment
/// request"). <c>backend/nswag.json</c> names <see cref="LeaveOutDefaultValues"/> in the setting
/// <c>jsonSerializerSettingsTransformationMethod</c>, through the variable <c>SerializerOptionsMethod</c>, so that the
/// generated code calls it and <c>Minioasis.Koha/Generated</c> holds only generated code (EX-003).
/// </summary>
internal static class KohaPatronSerializerSettings
{
    /// <summary>
    /// Leaves out every property that holds its default value, so that the generated <c>Patron</c> and
    /// <c>Patron_account_credit</c> types send only the properties that the adapter sets. Without it, the create would
    /// also send, for example, <c>"autorenew_checkouts": false</c> and <c>"check_previous_checkout": "yes"</c>, which
    /// Koha would store, and the payment would send <c>"date": "0001-01-01"</c>. The setting changes only what the
    /// client writes, not how it reads Koha's answers.
    /// </summary>
    public static JsonSerializerOptions LeaveOutDefaultValues(JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault;
        return options;
    }
}
