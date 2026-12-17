using System.Text.Json;

namespace Minioasis.Api.Shared.Errors;

/// <summary>
/// The messages of <c>Resources/errors.en.json</c>, which the build embeds in the assembly (ER-011). A unit test checks
/// that the file holds exactly one complete message for each client-visible error, and no other.
/// </summary>
internal sealed class ErrorMessageCatalog
{
    private const string ResourceName = "Minioasis.Api.Resources.errors.en.json";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { AllowDuplicateProperties = false };

    private ErrorMessageCatalog(IReadOnlyDictionary<string, ErrorMessage> messages)
    {
        Messages = messages;
    }

    /// <summary>Every message, by error code.</summary>
    public IReadOnlyDictionary<string, ErrorMessage> Messages
    {
        get;
    }

    /// <summary>Reads the embedded <c>Resources/errors.en.json</c>.</summary>
    public static ErrorMessageCatalog LoadEmbedded()
    {
        using var stream = typeof(ErrorMessageCatalog).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The embedded resource {ResourceName} is missing.");
        return new ErrorMessageCatalog(
            JsonSerializer.Deserialize<Dictionary<string, ErrorMessage>>(stream, Options)
            ?? throw new InvalidOperationException($"The embedded resource {ResourceName} is empty."));
    }

    /// <summary>The message of a client-visible error.</summary>
    public ErrorMessage Get(string code) =>
        Messages.TryGetValue(code, out var message)
            ? message
            : throw new InvalidOperationException($"No message exists for the error code {code}.");
}
