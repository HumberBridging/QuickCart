namespace QuickCart.Domain;

/// <summary>The "normal" case as a policy: handles null/empty codes and discounts nothing.
/// Now the loop needs no special-case `if`.</summary>
public sealed class NoDiscountPolicy : IDiscountPolicy
{
    public bool Handles(string? code) => string.IsNullOrWhiteSpace(code);
    public decimal CalculateDiscount(decimal subtotal) => 0m;
}
