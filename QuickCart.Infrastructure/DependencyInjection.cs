using Microsoft.Extensions.DependencyInjection;
using QuickCart.Application;
using QuickCart.Infrastructure.Repositories;
using QuickCart.Infrastructure.Services;

namespace QuickCart.Infrastructure;

/// <summary>
/// Registers the concrete outer-world services: the EF repositories and the fakes.
/// The <c>QuickCartDbContext</c> itself is registered by the composition root so its
/// connection string / provider options stay overridable (e.g. by the integration tests).
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddScoped<IProductRepository, EfProductRepository>();
        services.AddScoped<IOrderRepository, EfOrderRepository>();
        services.AddScoped<IPaymentGateway, FakePaymentGateway>();
        services.AddScoped<IEmailSender, LoggingEmailSender>();

        return services;
    }
}
