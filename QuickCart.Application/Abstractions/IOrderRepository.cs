using QuickCart.Domain;

namespace QuickCart.Application;

/// <summary>Persists placed orders.</summary>
public interface IOrderRepository
{
    Task SaveAsync(Order order, CancellationToken ct = default);
}
