using Minioasis.Koha.Generated.PatronCategories.Contracts;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Minioasis.Koha.Members.Adapters;

/// <summary>
/// The serializer settings of the generated patron categories client. <c>backend/nswag.json</c> names
/// <see cref="ReadUnusableEnrolmentPeriodAsNull"/> in the setting <c>jsonSerializerSettingsTransformationMethod</c>,
/// through the variable <c>SerializerOptionsMethod</c>, so that the generated code calls it and
/// <c>Minioasis.Koha/Generated</c> holds only generated code (EX-003).
/// </summary>
internal static class KohaPatronCategorySerializerSettings
{
    private const string EnrolmentPeriod = "enrolment_period";

    /// <summary>
    /// Reads an <c>enrolment_period</c> that is not a JSON number, such as a string, as <c>null</c>, so that one such
    /// category gives no membership length instead of failing the whole list (brief 004, part 3: "the membership
    /// length is the category's <c>enrolment_period</c> when that is a JSON number without a fraction and above 0,
    /// and <c>null</c> otherwise"). Every other property is read as before, so that, for example, an enrolment fee
    /// that is not a number still makes the answer invalid (brief 003, part 3).
    /// </summary>
    public static JsonSerializerOptions ReadUnusableEnrolmentPeriodAsNull(JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.TypeInfoResolver = new DefaultJsonTypeInfoResolver
        {
            Modifiers = { UseLenientEnrolmentPeriod },
        };
        return options;
    }

    private static void UseLenientEnrolmentPeriod(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Type != typeof(Patron_category))
        {
            return;
        }

        foreach (var property in typeInfo.Properties)
        {
            if (property.Name == EnrolmentPeriod)
            {
                property.CustomConverter = new NumberOrNullConverter();
            }
        }
    }

    /// <summary>A JSON number that fits a <see cref="double"/> is read as it is, and any other value as <c>null</c>.</summary>
    private sealed class NumberOrNullConverter : JsonConverter<double?>
    {
        public override bool HandleNull => true;

        public override double? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Number && reader.TryGetDouble(out var number))
            {
                return number;
            }

            reader.Skip();
            return null;
        }

        public override void Write(Utf8JsonWriter writer, double? value, JsonSerializerOptions options)
        {
            ArgumentNullException.ThrowIfNull(writer);
            if (value is { } number)
            {
                writer.WriteNumberValue(number);
            }
            else
            {
                writer.WriteNullValue();
            }
        }
    }
}
