using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Services;
using SmartFix.Domain.Enums;

namespace SmartFix.Infrastructure.Payments;

/// <summary>
/// Fully functional manual provider: cash, bank transfer and InstaPay with administrator review of uploaded proofs.
/// Bank/InstaPay details come from PLATFORM_SETTINGS.
/// </summary>
public class ManualPaymentProvider : IPaymentProvider
{
    private readonly IPlatformSettingsProvider _settings;
    public ManualPaymentProvider(IPlatformSettingsProvider settings) => _settings = settings;

    public string Name => "Manual";
    public bool Supports(PaymentMethod method) => method is PaymentMethod.CASH or PaymentMethod.BANK_TRANSFER or PaymentMethod.INSTAPAY;

    public async Task<PaymentInstructions> InitiateAsync(PaymentMethod method, decimal amount, string currency, CancellationToken ct = default)
    {
        var s = await _settings.GetAsync(ct);
        return method switch
        {
            PaymentMethod.BANK_TRANSFER => new PaymentInstructions(Name, method, true, s.BankName, s.BankAccountName, s.BankAccountNumber, s.BankIban, null, null),
            PaymentMethod.INSTAPAY => new PaymentInstructions(Name, method, true, null, s.BankAccountName, null, null, s.InstaPayHandle, null),
            _ => new PaymentInstructions(Name, method, false, null, null, null, null, null, null)
        };
    }
}

/// <summary>
/// STUB — NOT A WORKING INTEGRATION. Placeholder showing where an online gateway (Paymob, Fawry, ...) plugs in.
/// It is intentionally not registered as an active provider. A real implementation would:
///   1. Create an order/payment intent through the gateway API and return a RedirectUrl/iframe token.
///   2. Expose a webhook endpoint that verifies the gateway HMAC signature and marks the payment CONFIRMED.
///   3. Store the gateway transaction id in Payment.ProviderReference.
/// </summary>
public class GatewayPaymentProviderStub : IPaymentProvider
{
    public string Name => "GatewayStub";
    public bool Supports(PaymentMethod method) => false;
    public Task<PaymentInstructions> InitiateAsync(PaymentMethod method, decimal amount, string currency, CancellationToken ct = default)
        => throw new NotSupportedException("Online payment gateways are not integrated yet. See backend/README.md.");
}
