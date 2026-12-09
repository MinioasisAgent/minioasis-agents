namespace Minioasis.Api.Shared.Errors;

/// <summary>
/// The English text of a client-visible error. The detail may hold placeholders such as <c>{id}</c>.
/// </summary>
internal sealed record ErrorMessage(string Title, string Detail)
{
    /// <summary>The defaults of a message without any: the one shared empty set, so that equal messages compare equal.</summary>
    public static IReadOnlyDictionary<string, string> NoDefaults { get; } = new Dictionary<string, string>();

    /// <summary>
    /// The text of a placeholder for an error that supplies no value for it, such as "no reason given" for the
    /// <c>{reasons}</c> of <c>loans.refused</c> (brief 007, part 3, rule 6).
    /// </summary>
    public IReadOnlyDictionary<string, string> Defaults { get; init; } = NoDefaults;
}
