using SmartFix.Domain.Entities;
using SmartFix.Domain.Services;

namespace SmartFix.Application.Services;

/// <summary>Application-level pricing facade: pulls live platform settings and delegates to the domain calculator.</summary>
public class PricingService
{
    private readonly IPlatformSettingsProvider _settings;

    public PricingService(IPlatformSettingsProvider settings) => _settings = settings;

    public async Task<PriceQuote> QuoteAsync(Service service, decimal quantity, bool isUrgent, CancellationToken ct = default)
    {
        var s = await _settings.GetAsync(ct);
        return PricingCalculator.Calculate(service.PricingUnit, service.BasePrice, quantity, isUrgent,
            s.UrgentSurchargeRate, s.CommissionRate, service.Currency, s.MaxQuantity);
    }
}
