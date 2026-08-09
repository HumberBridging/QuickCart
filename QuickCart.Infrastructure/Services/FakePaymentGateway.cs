using QuickCart.Application;

namespace QuickCart.Infrastructure.Services;

/// <summary>
/// A stand-in payment gateway — never talks to a real processor. The magic reference
/// "DECLINE" (case-insensitive) forces the failure path so we can demo/test declines.
/// </summary>
public sealed class FakePaymentGateway : IPaymentGateway
{
    public Task<PaymentResult> ChargeAsync(decimal amount, string reference, CancellationToken ct = default)
    {
        if (string.Equals(reference, "DECLINE", StringComparison.OrdinalIgnoreCase))
            return Task.FromResult(PaymentResult.Declined("Card declined."));

        return Task.FromResult(PaymentResult.Ok($"tx-{Guid.NewGuid():N}"));
    }
}
