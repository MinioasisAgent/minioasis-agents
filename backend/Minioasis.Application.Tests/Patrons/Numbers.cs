using System.Globalization;

namespace Minioasis.Application.Tests.Patrons;

/// <summary>Reads a number that a test writes as text, as ASP.NET binds it from a JSON number.</summary>
internal static class Numbers
{
    public static decimal? Read(string? literal) =>
        literal is null ? null : decimal.Parse(literal, NumberStyles.Float, CultureInfo.InvariantCulture);
}
