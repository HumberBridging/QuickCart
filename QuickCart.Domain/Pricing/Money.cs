namespace QuickCart.Domain;

/// <summary>Money rounding rule for the whole domain: 2dp, half away from zero.</summary>
public static class Money
{
    public static decimal Round(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
