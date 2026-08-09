using Moq;
using QuickCart.Application;
using QuickCart.Domain;

namespace QuickCart.UnitTests;

public class CheckoutServiceTests
{
    // ---- Test helpers ---------------------------------------------------

    private static Product ProductA(decimal unitPrice = 25.00m, int stock = 10)
        => new("SKU-A", "Widget", unitPrice, stock);

    private static Product ProductB(decimal unitPrice = 10.00m, int stock = 10)
        => new("SKU-B", "Gadget", unitPrice, stock);

    /// <summary>The four mocks plus the service under test, so each test can Setup/Verify.</summary>
    private sealed record Harness(
        CheckoutService Service,
        Mock<IProductRepository> Products,
        Mock<IOrderRepository> Orders,
        Mock<IPaymentGateway> Gateway,
        Mock<IEmailSender> Email);

    /// <summary>
    /// Fresh loose mocks + a REAL OrderPricer (pure, fast — never mocked). Charging the
    /// gateway with the right total therefore proves the whole pricing pipeline ran.
    /// </summary>
    private static Harness CreateHarness()
    {
        var products = new Mock<IProductRepository>();
        var orders = new Mock<IOrderRepository>();
        var gateway = new Mock<IPaymentGateway>();
        var email = new Mock<IEmailSender>();

        var pricer = new OrderPricer(
            new IDiscountPolicy[]
            {
                new PercentageDiscountPolicy("SAVE10", 0.10m),
                new PercentageDiscountPolicy("VIP",    0.15m),
                new NoDiscountPolicy(),
            },
            new TaxCalculator(0.13m));

        var service = new CheckoutService(
            products.Object, orders.Object, gateway.Object, email.Object, pricer);

        return new Harness(service, products, orders, gateway, email);
    }

    /// <summary>Standard request: 2x SKU-A + 1x SKU-B, with an optional discount code.</summary>
    private static CheckoutRequest StandardRequest(string? discountCode = null)
        => new(
            new[] { new CheckoutLine("SKU-A", 2), new CheckoutLine("SKU-B", 1) },
            "buyer@test.com",
            "ref-1",
            discountCode);

    // ---- Happy path -----------------------------------------------------

    [Fact]
    public async Task CheckoutAsync_ValidCart_NoDiscount_ChargesTotal_SavesOrder_SendsEmail()
    {
        // Arrange
        var harness = CreateHarness();

        harness.Products.Setup(r => r.GetBySkuAsync("SKU-A", It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProductA());

        harness.Products.Setup(r => r.GetBySkuAsync("SKU-B", It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProductB());

        harness.Gateway.Setup(g => g.ChargeAsync(It.IsAny<decimal>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentResult.Ok("tx-1"));

        // Act
        var result = await harness.Service.CheckoutAsync(StandardRequest(), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.Succeeded);
        Assert.NotNull(result.Order);
        Assert.Equal(67.80m, result.Order!.Total);

        harness.Gateway.Verify(g => g.ChargeAsync(67.80m, "ref-1", It.IsAny<CancellationToken>()), Times.Once);
        harness.Orders.Verify(o => o.SaveAsync(It.IsAny<Order>(), It.IsAny<CancellationToken>()), Times.Once);
        harness.Email.Verify(e => e.SendConfirmationAsync("buyer@test.com", It.IsAny<Order>(), It.IsAny<CancellationToken>()), Times.Once);
        harness.Products.Verify(r => r.DecrementStockAsync("SKU-A", 2, It.IsAny<CancellationToken>()), Times.Once);
        harness.Products.Verify(r => r.DecrementStockAsync("SKU-B", 1, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("SAVE10", 61.02)] // 10% off before tax
    [InlineData("VIP",    57.63)] // 15% off before tax
    public async Task CheckoutAsync_WithDiscount_ChargesDiscountedTotal(string discountCode, decimal expectedTotal)
    {
        // Arrange
        var h = CreateHarness();
        h.Products.Setup(r => r.GetBySkuAsync("SKU-A", It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProductA());
        h.Products.Setup(r => r.GetBySkuAsync("SKU-B", It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProductB());
        h.Gateway.Setup(g => g.ChargeAsync(It.IsAny<decimal>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentResult.Ok("tx-1"));

        // Act
        var result = await h.Service.CheckoutAsync(StandardRequest(discountCode), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.Succeeded);
        Assert.Equal(expectedTotal, result.Order!.Total);
        h.Gateway.Verify(g => g.ChargeAsync(expectedTotal, "ref-1", It.IsAny<CancellationToken>()), Times.Once);
    }

    // ---- Stub drives the total (state verification made explicit) -------

    [Fact]
    public async Task CheckoutAsync_TotalComesFromRepositoryPrices()
    {
        // Arrange — repository feeds SKU-A at 30.00 instead of 25.00.
        var h = CreateHarness();
        h.Products.Setup(r => r.GetBySkuAsync("SKU-A", It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProductA(unitPrice: 30.00m));
        h.Products.Setup(r => r.GetBySkuAsync("SKU-B", It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProductB());
        h.Gateway.Setup(g => g.ChargeAsync(It.IsAny<decimal>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentResult.Ok("tx-1"));

        // Act
        var result = await h.Service.CheckoutAsync(StandardRequest(), TestContext.Current.CancellationToken);

        // Assert — subtotal 2*30 + 1*10 = 70.00, tax 9.10, total 79.10, driven by the stub.
        Assert.True(result.Succeeded);
        Assert.Equal(79.10m, result.Order!.Total);
        h.Gateway.Verify(g => g.ChargeAsync(79.10m, "ref-1", It.IsAny<CancellationToken>()), Times.Once);
    }

    // ---- Declined payment — the critical negative path -----------------

    [Fact]
    public async Task CheckoutAsync_PaymentDeclined_Fails_SavesNoOrder_SendsNoEmail_LeavesStock()
    {
        // Arrange
        var h = CreateHarness();
        h.Products.Setup(r => r.GetBySkuAsync("SKU-A", It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProductA());
        h.Products.Setup(r => r.GetBySkuAsync("SKU-B", It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProductB());
        h.Gateway.Setup(g => g.ChargeAsync(It.IsAny<decimal>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentResult.Declined("Card declined"));

        // Act
        var result = await h.Service.CheckoutAsync(StandardRequest(), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.Succeeded);
        Assert.Contains("Payment declined", result.Error);

        h.Orders.Verify(o => o.SaveAsync(It.IsAny<Order>(), It.IsAny<CancellationToken>()), Times.Never);
        h.Email.Verify(e => e.SendConfirmationAsync(It.IsAny<string>(), It.IsAny<Order>(), It.IsAny<CancellationToken>()), Times.Never);
        h.Products.Verify(r => r.DecrementStockAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ---- Validation paths — fail BEFORE charging -----------------------

    [Fact]
    public async Task CheckoutAsync_EmptyCart_Fails_DoesNotCharge()
    {
        // Arrange
        var h = CreateHarness();
        var request = new CheckoutRequest(Array.Empty<CheckoutLine>(), "buyer@test.com", "ref-1");

        // Act
        var result = await h.Service.CheckoutAsync(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.Succeeded);
        Assert.Equal("Cart is empty.", result.Error);
        h.Gateway.Verify(g => g.ChargeAsync(It.IsAny<decimal>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CheckoutAsync_UnknownProduct_Fails_DoesNotCharge()
    {
        // Arrange
        var h = CreateHarness();
        h.Products.Setup(r => r.GetBySkuAsync("SKU-A", It.IsAny<CancellationToken>()))
            .ReturnsAsync((Product?)null);

        // Act
        var result = await h.Service.CheckoutAsync(StandardRequest(), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.Succeeded);
        Assert.Contains("Unknown product", result.Error);

        h.Gateway.Verify(g => g.ChargeAsync(It.IsAny<decimal>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        h.Orders.Verify(o => o.SaveAsync(It.IsAny<Order>(), It.IsAny<CancellationToken>()), Times.Never);
        h.Email.Verify(e => e.SendConfirmationAsync(It.IsAny<string>(), It.IsAny<Order>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CheckoutAsync_InsufficientStock_Fails_DoesNotCharge()
    {
        // Arrange — only 1 in stock, but the request asks for 2.
        var h = CreateHarness();
        h.Products.Setup(r => r.GetBySkuAsync("SKU-A", It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProductA(stock: 1));

        // Act
        var result = await h.Service.CheckoutAsync(StandardRequest(), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.Succeeded);
        Assert.Contains("Not enough stock", result.Error);
        h.Gateway.Verify(g => g.ChargeAsync(It.IsAny<decimal>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CheckoutAsync_NonPositiveQuantity_Fails_DoesNotCallRepository()
    {
        // Arrange — quantity 0 is rejected before the repository is ever touched.
        var h = CreateHarness();
        var request = new CheckoutRequest(
            new[] { new CheckoutLine("SKU-A", 0) }, "buyer@test.com", "ref-1");

        // Act
        var result = await h.Service.CheckoutAsync(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.Succeeded);
        h.Products.Verify(r => r.GetBySkuAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        h.Gateway.Verify(g => g.ChargeAsync(It.IsAny<decimal>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
