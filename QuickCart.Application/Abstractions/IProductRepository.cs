using QuickCart.Domain;

namespace QuickCart.Application;

/// <summary>Data access for products. STUB this in unit tests; real EF Core arrives in stage 04.</summary>
public interface IProductRepository
{
    Task<Product?> GetBySkuAsync(string sku, CancellationToken ct = default);
    Task DecrementStockAsync(string sku, int quantity, CancellationToken ct = default);
}
