using Microsoft.EntityFrameworkCore;
using QuickCart.Application;
using QuickCart.Domain;
using QuickCart.Infrastructure.Persistence;

namespace QuickCart.Infrastructure.Repositories;

/// <summary>EF Core-backed product catalogue. Stock changes go through the domain method.</summary>
public sealed class EfProductRepository : IProductRepository
{
    private readonly QuickCartDbContext _db;

    public EfProductRepository(QuickCartDbContext db) => _db = db;

    public Task<Product?> GetBySkuAsync(string sku, CancellationToken ct = default) =>
        _db.Products.FirstOrDefaultAsync(p => p.Sku == sku, ct);

    public async Task DecrementStockAsync(string sku, int quantity, CancellationToken ct = default)
    {
        var product = await _db.Products.FirstOrDefaultAsync(p => p.Sku == sku, ct)
            ?? throw new InvalidOperationException($"Unknown product: {sku}.");

        product.RemoveStock(quantity); // domain rule enforced here
        await _db.SaveChangesAsync(ct);
    }
}
