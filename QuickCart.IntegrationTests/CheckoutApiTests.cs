using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Moq;
using QuickCart.Domain;

namespace QuickCart.IntegrationTests;

/// <summary>
/// Drives the real app over HTTP against a real SQL Server test database. Every test resets to
/// a 10/10 stock, zero-order baseline first, so they are independent and order-independent.
/// </summary>
public sealed class CheckoutApiTests : IClassFixture<QuickCartWebFactory>, IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly QuickCartWebFactory _factory;
    private readonly ITestOutputHelper _output;

    public CheckoutApiTests(QuickCartWebFactory factory, ITestOutputHelper output)
    {
        _factory = factory;
        _output = output;
    }

    // Reset before every test, and surface the standing server + throwaway DB name in test output.
    public async ValueTask InitializeAsync()
    {
        _output.WriteLine(_factory.Description);
        await _factory.ResetAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    // ---- 1. Happy path, no discount -----------------------------------

    [Fact]
    public async Task Checkout_ValidCart_NoDiscount_Returns200_AndTotal6780()
    {
        // Arrange
        var client = _factory.CreateClient();

        // Act
        var response = await client.PostAsJsonAsync("/api/checkout", Payload(), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<CheckoutResultDto>(Json, Ct);
        Assert.NotNull(result);
        Assert.True(result!.Succeeded);
        Assert.Equal(67.80m, result.Order!.Total);
    }

    // ---- 2. Discounts --------------------------------------------------

    [Theory]
    [InlineData("SAVE10", 61.02)]
    [InlineData("VIP", 57.63)]
    public async Task Checkout_WithDiscount_ReturnsDiscountedTotal(string discountCode, decimal expectedTotal)
    {
        // Arrange
        var client = _factory.CreateClient();

        // Act
        var response = await client.PostAsJsonAsync("/api/checkout", Payload(discountCode: discountCode), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<CheckoutResultDto>(Json, Ct);
        Assert.NotNull(result);
        Assert.Equal(expectedTotal, result!.Order!.Total);
    }

    // ---- 3. The integration payoff: real EF write path ----------------

    [Fact]
    public async Task Checkout_ValidCart_PersistsOrder_AndDecrementsStock()
    {
        // Arrange
        var client = _factory.CreateClient();

        // Act
        var response = await client.PostAsJsonAsync("/api/checkout", Payload(), Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        // Assert — read straight from SQL Server via a fresh context.
        await using var db = _factory.NewDbContext();

        var orders = await db.Orders.ToListAsync(Ct);
        Assert.Single(orders);
        Assert.Equal(67.80m, orders[0].Total);

        var skuA = await db.Products.FirstAsync(p => p.Sku == "SKU-A", Ct);
        var skuB = await db.Products.FirstAsync(p => p.Sku == "SKU-B", Ct);
        Assert.Equal(8, skuA.Stock); // started at 10, bought 2
        Assert.Equal(9, skuB.Stock); // started at 10, bought 1
    }

    // ---- 4. Declined payment — nothing persists, no email -------------

    [Fact]
    public async Task Checkout_PaymentDeclined_Returns400_NoOrderPersisted_NoEmail()
    {
        // Arrange
        var client = _factory.CreateClient();

        // Act
        var response = await client.PostAsJsonAsync("/api/checkout", Payload(paymentReference: "DECLINE"), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(Ct);
        Assert.Contains("declined", body, StringComparison.OrdinalIgnoreCase);

        await using var db = _factory.NewDbContext();
        Assert.Equal(0, await db.Orders.CountAsync(Ct));
        Assert.Equal(10, (await db.Products.FirstAsync(p => p.Sku == "SKU-A", Ct)).Stock);
        Assert.Equal(10, (await db.Products.FirstAsync(p => p.Sku == "SKU-B", Ct)).Stock);

        _factory.EmailMock.Verify(
            e => e.SendConfirmationAsync(It.IsAny<string>(), It.IsAny<Order>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    // ---- 5. Unknown product -------------------------------------------

    [Fact]
    public async Task Checkout_UnknownProduct_Returns400()
    {
        // Arrange
        var client = _factory.CreateClient();
        var payload = new
        {
            items = new[] { new { sku = "SKU-Z", quantity = 1 } },
            customerEmail = "buyer@test.com",
            paymentReference = "OK",
            discountCode = (string?)null,
        };

        // Act
        var response = await client.PostAsJsonAsync("/api/checkout", payload, Ct);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(Ct);
        Assert.Contains("Unknown product", body);

        await using var db = _factory.NewDbContext();
        Assert.Equal(0, await db.Orders.CountAsync(Ct));
    }

    // ---- 6. Insufficient stock ----------------------------------------

    [Fact]
    public async Task Checkout_InsufficientStock_Returns400()
    {
        // Arrange
        var client = _factory.CreateClient();
        var payload = new
        {
            items = new[] { new { sku = "SKU-A", quantity = 999 } },
            customerEmail = "buyer@test.com",
            paymentReference = "OK",
            discountCode = (string?)null,
        };

        // Act
        var response = await client.PostAsJsonAsync("/api/checkout", payload, Ct);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(Ct);
        Assert.Contains("Not enough stock", body);

        await using var db = _factory.NewDbContext();
        Assert.Equal(10, (await db.Products.FirstAsync(p => p.Sku == "SKU-A", Ct)).Stock);
        Assert.Equal(10, (await db.Products.FirstAsync(p => p.Sku == "SKU-B", Ct)).Stock);
    }

    // ---- 7. Smoke: home page renders the catalogue --------------------

    [Fact]
    public async Task HomePage_Returns200_ShowsWidget()
    {
        // Arrange
        var client = _factory.CreateClient();

        // Act
        var response = await client.GetAsync("/", Ct);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync(Ct);
        Assert.Contains("Widget", html);
    }

    // ---- Helpers -------------------------------------------------------

    /// <summary>Standard cart payload (2x SKU-A + 1x SKU-B) with optional reference/discount.</summary>
    private static object Payload(string paymentReference = "OK", string? discountCode = null) => new
    {
        items = new[]
        {
            new { sku = "SKU-A", quantity = 2 },
            new { sku = "SKU-B", quantity = 1 },
        },
        customerEmail = "buyer@test.com",
        paymentReference,
        discountCode,
    };

    private sealed record CheckoutResultDto(bool Succeeded, OrderDto? Order, string? Error);
    private sealed record OrderDto(Guid Id, decimal Subtotal, decimal Discount, decimal Tax, decimal Total);
}
