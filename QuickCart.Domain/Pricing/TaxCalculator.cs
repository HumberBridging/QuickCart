namespace QuickCart.Domain;

/// <summary>Applies a flat tax rate to the taxable amount. Default 13% (matches the SOLID numbers).</summary>
public sealed class TaxCalculator
{
    private readonly decimal _rate;

    public TaxCalculator(decimal rate = 0.13m) => _rate = rate;

    public decimal CalculateTax(decimal taxable) => Money.Round(taxable * _rate);
}
