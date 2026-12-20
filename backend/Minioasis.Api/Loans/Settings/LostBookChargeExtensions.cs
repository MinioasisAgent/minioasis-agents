using Microsoft.Extensions.Options;
using Minioasis.Application.Loans.UseCases;

namespace Minioasis.Api.Loans.Settings;

/// <summary>
/// The charge for a lost book (brief 039, rule 6): the setting <c>MINIOASIS_LOST_BOOK_PRICE_MULTIPLE</c>, its startup
/// check, and the <see cref="LostBookCharge"/> that the loan operations read the multiple from.
/// </summary>
internal static class LostBookChargeExtensions
{
    /// <summary>
    /// Registers the setting and its startup check, and the charge (AR-005). The check refuses a value that
    /// <see cref="LostBookCharge.TryCreate"/> refuses, such as a missing value, <c>0.5</c>, <c>11</c>, or <c>1.255</c>.
    /// The message names the setting.
    /// </summary>
    public static IServiceCollection AddLostBookCharge(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<LostBookPriceMultipleOptions>()
            .Configure(options => options.Multiple = configuration[LostBookPriceMultipleOptions.MultipleSetting])
            .Validate(
                options => LostBookCharge.TryCreate(options.Multiple, out _),
                $"{LostBookPriceMultipleOptions.MultipleSetting} must be a number from 1 to 10 with at most two decimals, such as 2.")
            .ValidateOnStart();

        services.AddSingleton(provider =>
        {
            LostBookCharge.TryCreate(provider.GetRequiredService<IOptions<LostBookPriceMultipleOptions>>().Value.Multiple, out var charge);
            return charge!;
        });
        return services;
    }
}
