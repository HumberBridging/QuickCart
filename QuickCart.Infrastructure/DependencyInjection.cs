using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QuickCart.Application;
using QuickCart.Infrastructure.Persistence;
using QuickCart.Infrastructure.Repositories;
using QuickCart.Infrastructure.Services;

namespace QuickCart.Infrastructure;

/// <summary>Registers everything the outer world needs: the DbContext, EF repositories, and fakes.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<QuickCartDbContext>(options => options.UseSqlServer(connectionString));

        services.AddScoped<IProductRepository, EfProductRepository>();
        services.AddScoped<IOrderRepository, EfOrderRepository>();
        services.AddScoped<IPaymentGateway, FakePaymentGateway>();
        services.AddScoped<IEmailSender, LoggingEmailSender>();

        return services;
    }
}
