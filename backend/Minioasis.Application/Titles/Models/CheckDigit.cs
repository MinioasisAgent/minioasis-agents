namespace Minioasis.Application.Titles.Models;

/// <summary>
/// The check digit that an ISBN of 10 characters (brief 013, rule 3) and an ISSN (brief 048, rule 1) share.
/// </summary>
internal static class CheckDigit
{
    private const int Modulus = 11;

    /// <summary>
    /// Whether the last character of <paramref name="characters"/> is the correct check digit. The characters are
    /// multiplied by their distance from the end, from the length of the text down to 1, where <c>X</c> counts as 10,
    /// and the sum must be divisible by 11. The text must hold only ASCII digits, of which the last may be <c>X</c>.
    /// </summary>
    public static bool IsCorrect(string characters) =>
        characters.Select((character, index) => (character == 'X' ? 10 : character - '0') * (characters.Length - index)).Sum()
            % Modulus == 0;
}
