using Microsoft.EntityFrameworkCore;
using QuickCart.Application;
using QuickCart.Domain;
using QuickCart.Infrastructure;
using QuickCart.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// --- EF Core DbContext: config-driven + resilient. Kept in the composition root so
//     the connection string / provider options stay overridable (the integration tests
//     remove this registration and re-add it against a throwaway test database). ---
builder.Services.AddDbContext<QuickCartDbContext>(o =>
    o.UseSqlServer(
        builder.Configuration.GetConnectionString("Default"),
        sql => sql.EnableRetryOnFailure()));

// --- Concrete infrastructure services: EF repositories + fake gateway/email. ---
builder.Services.AddInfrastructure();

// --- Pricing engine (pure domain), registered as services. ---
builder.Services.AddSingleton<IEnumerable<IDiscountPolicy>>(_ => new IDiscountPolicy[]
{
    new PercentageDiscountPolicy("SAVE10", 0.10m),
    new PercentageDiscountPolicy("VIP",    0.15m),
    new NoDiscountPolicy(),
});
builder.Services.AddSingleton(new TaxCalculator(0.13m));
builder.Services.AddSingleton(sp => new OrderPricer(
    sp.GetRequiredService<IEnumerable<IDiscountPolicy>>(),
    sp.GetRequiredService<TaxCalculator>()));

// --- The application service the UI and the JSON API both use. ---
builder.Services.AddScoped<CheckoutService>();

builder.Services.AddRazorPages();
builder.Services.AddSession();

var app = builder.Build();

// Apply migrations and seed the catalogue on startup.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<QuickCartDbContext>();
    db.Database.Migrate();

    if (!db.Products.Any())
    {
        db.Products.Add(new Product("SKU-A", "Widget", 25.00m, 10));
        db.Products.Add(new Product("SKU-B", "Gadget", 10.00m, 10));
        db.SaveChanges();
    }
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();

app.UseSession();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

// --- JSON checkout endpoint (used by stage 05 integration tests). ---
app.MapPost("/api/checkout", async (CheckoutRequest request, CheckoutService checkout, CancellationToken ct) =>
{
    var result = await checkout.CheckoutAsync(request, ct);
    return result.Succeeded
        ? Results.Ok(result)
        : Results.BadRequest(new { error = result.Error });
});

app.Run();

// Exposed so stage 05's WebApplicationFactory<Program> can reference the entry point.
public partial class Program { }
