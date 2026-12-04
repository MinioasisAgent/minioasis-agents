// HANDWRITTEN, NOT GENERATED. NSwag does not create, change, or delete this file, so regenerating the client keeps it.
//
// It implements the partial method that the generated GeneratedKohaPatronClient declares for its serializer
// settings (brief 003, part 7, "The create request" and "The payment request"). A partial method must be implemented
// in the same namespace and class as its declaration, which is why the file sits beside the generated client.
//
// Leaving out every property that holds its default value makes the generated Patron and Patron_account_credit types
// send only the properties that the adapter sets. Without it, the create would also send, for example,
// "autorenew_checkouts": false and "check_previous_checkout": "yes", which Koha would store, and the payment would
// send "date": "0001-01-01". The setting changes only what the client writes, not how it reads Koha's answers.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Minioasis.Koha.Generated.Patrons;

public partial class GeneratedKohaPatronClient
{
    static partial void UpdateJsonSerializerSettings(JsonSerializerOptions settings) =>
        settings.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault;
}
