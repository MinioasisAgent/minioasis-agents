using Minioasis.Application.Loans.UseCases;

namespace Minioasis.Application.Tests.Loans.TestDoubles;

/// <summary>The charge for a lost book, as Api builds it from <c>MINIOASIS_LOST_BOOK_PRICE_MULTIPLE</c>.</summary>
internal static class LostBookCharges
{
    public static LostBookCharge Of(string multiple = "2") =>
        LostBookCharge.TryCreate(multiple, out var charge) ? charge : throw new ArgumentOutOfRangeException(nameof(multiple));
}
