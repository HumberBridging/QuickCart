namespace QuickCart.Domain;

/// <summary>
/// Same shape as the SOLID session's discount policy: one method decides whether this
/// policy handles a code, another works out the discount. Add a discount = add a class.
/// </summary>
public interface IDiscountPolicy
{
    bool Handles(string? code);
    decimal CalculateDiscount(decimal subtotal);
}
