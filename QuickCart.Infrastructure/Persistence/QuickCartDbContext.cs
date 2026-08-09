using Microsoft.EntityFrameworkCore;
using QuickCart.Domain;

namespace QuickCart.Infrastructure.Persistence;

/// <summary>
/// EF Core context. Maps the domain <see cref="Product"/> directly (constructor binding +
/// backing field for the private-set Stock) and orders via the <see cref="OrderRecord"/>
/// persistence model. No EF attributes leak into the Domain project.
/// </summary>
public sealed class QuickCartDbContext : DbContext
{
    public QuickCartDbContext(DbContextOptions<QuickCartDbContext> options) : base(options) { }

    public DbSet<Product> Products => Set<Product>();
    public DbSet<OrderRecord> Orders => Set<OrderRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>(product =>
        {
            product.HasKey(p => p.Sku);
            product.Property(p => p.Sku).HasMaxLength(64);
            product.Property(p => p.Name).HasMaxLength(200);
            product.Property(p => p.UnitPrice).HasPrecision(18, 2);
            // Stock has a private setter; EF writes it through the backing field.
            product.Property(p => p.Stock);
        });

        modelBuilder.Entity<OrderRecord>(order =>
        {
            order.HasKey(o => o.Id);
            order.Property(o => o.CustomerEmail).HasMaxLength(256);
            order.Property(o => o.Status).HasMaxLength(32);
            order.Property(o => o.Subtotal).HasPrecision(18, 2);
            order.Property(o => o.Discount).HasPrecision(18, 2);
            order.Property(o => o.Tax).HasPrecision(18, 2);
            order.Property(o => o.Total).HasPrecision(18, 2);
            order.OwnsMany(o => o.Lines, line =>
            {
                line.WithOwner().HasForeignKey("OrderRecordId");
                line.HasKey(l => l.Id);
                line.Property(l => l.Sku).HasMaxLength(64);
                line.Property(l => l.UnitPrice).HasPrecision(18, 2);
            });
        });
    }
}
