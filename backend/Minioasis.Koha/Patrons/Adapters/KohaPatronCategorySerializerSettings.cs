using Minioasis.Koha.Generated.PatronCategories.Contracts;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Minioasis.Koha.Patrons.Adapters;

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
    /// <remarks>
    /// The generated <c>enrolment_period</c> property, of type <c>double?</c>, is replaced with one of type
    /// <see cref="JsonElement"/> that sets the generated property. A <see cref="JsonElement"/> takes any JSON value,
    /// and the serializer reads it whole, also when it spans the blocks in which a stream is read, so this needs no
    /// converter of its own. The property has no getter, so it is read only: nothing in Minioasis writes a
    /// <see cref="Patron_category"/> with these settings, because the create is sent by
    /// <c>KohaAddPatronCategoryAdapter</c>; a writer that used them would leave out <c>enrolment_period</c>.
    /// </remarks>
    public static JsonSerializerOptions ReadUnusableEnrolmentPeriodAsNull(JsonSerializerOptions options)
    {
        options.TypeInfoResolver = new DefaultJsonTypeInfoResolver
        {
            Modifiers =
            {
                typeInfo =>
                {
                    if (typeInfo.Type != typeof(Patron_category))
                    {
                        return;
                    }

                    var generated = typeInfo.Properties.Single(property => property.Name == EnrolmentPeriod);
                    typeInfo.Properties.Remove(generated);

                    var anyValue = typeInfo.CreateJsonPropertyInfo(typeof(JsonElement), EnrolmentPeriod);
                    anyValue.Set = (category, value) => ((Patron_category)category).Enrolment_period =
                        value is JsonElement { ValueKind: JsonValueKind.Number } number && number.TryGetDouble(out var period)
                            ? period
                            : null;
                    typeInfo.Properties.Add(anyValue);
                },
            },
        };
        return options;
    }
}
