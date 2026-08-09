using QuickCart.Application;
using QuickCart.Domain;
using QuickCart.Infrastructure.Persistence;

namespace QuickCart.Infrastructure.Repositories;

/// <summary>Persists a domain <see cref="Order"/> by mapping it to an <see cref="OrderRecord"/>.</summary>
public sealed class EfOrderRepository : IOrderRepository
{
    private readonly QuickCartDbContext _db;

    public EfOrderRepository(QuickCartDbContext db) => _db = db;

    public async Task SaveAsync(Order order, CancellationToken ct = default)
    {
        var record = new OrderRecord
        {
            Id = order.Id,
            CustomerEmail = order.CustomerEmail,
            Subtotal = order.Subtotal,
            Discount = order.Discount,
            Tax = order.Tax,
            Total = order.Total,
            Status = order.Status.ToString(),
            CreatedAt = order.CreatedAt,
            Lines = order.Items
                .Select(i => new OrderLineRecord
                {
                    Sku = i.Sku,
                    Quantity = i.Quantity,
                    UnitPrice = i.UnitPrice,
                })
                .ToList(),
        };

        _db.Orders.Add(record);
        await _db.SaveChangesAsync(ct);
    }
}
