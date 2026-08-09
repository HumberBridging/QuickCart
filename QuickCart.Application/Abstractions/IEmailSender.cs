using QuickCart.Domain;

namespace QuickCart.Application;

/// <summary>Sends the order confirmation. MOCK and VERIFY it was called — mock it even in integration tests.</summary>
public interface IEmailSender
{
    Task SendConfirmationAsync(string toEmail, Order order, CancellationToken ct = default);
}
