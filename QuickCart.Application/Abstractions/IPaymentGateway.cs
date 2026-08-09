namespace QuickCart.Application;

/// <summary>The external payment service. MOCK and VERIFY this in stage 03 — never call a real one in a test.</summary>
public interface IPaymentGateway
{
    Task<PaymentResult> ChargeAsync(decimal amount, string reference, CancellationToken ct = default);
}

public sealed record PaymentResult(bool Succeeded, string? TransactionId = null, string? Message = null)
{
    public static PaymentResult Ok(string transactionId) => new(true, transactionId);
    public static PaymentResult Declined(string message) => new(false, Message: message);
}
