using Microsoft.Extensions.Logging;
using QuickCart.Application;
using QuickCart.Domain;

namespace QuickCart.Infrastructure.Services;

/// <summary>An email sender that just logs — safe for demos and tests, never sends real mail.</summary>
public sealed class LoggingEmailSender : IEmailSender
{
    private readonly ILogger<LoggingEmailSender> _logger;

    public LoggingEmailSender(ILogger<LoggingEmailSender> logger) => _logger = logger;

    public Task SendConfirmationAsync(string toEmail, Order order, CancellationToken ct = default)
    {
        _logger.LogInformation(
            "Confirmation for order {OrderId} (${Total}) -> {Email}",
            order.Id, order.Total, toEmail);
        return Task.CompletedTask;
    }
}
