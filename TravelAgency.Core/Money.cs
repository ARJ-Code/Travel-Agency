namespace TravelAgency.Core;

public static class Money
{
    // amounts are rounded once, at the end of a calculation, to cents
    public static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

    // the currencies without cents for Stripe (https://docs.stripe.com/currencies#zero-decimal)
    private static readonly HashSet<string> ZeroDecimal = new(StringComparer.OrdinalIgnoreCase)
    {
        "BIF", "CLP", "DJF", "GNF", "JPY", "KMF", "KRW", "MGA", "PYG", "RWF", "UGX", "VND", "VUV", "XAF", "XOF", "XPF"
    };

    private static decimal Factor(string currency) => ZeroDecimal.Contains(currency) ? 1 : 100;

    // an amount in the smallest unit of its currency (cents), as payment gateways expect it
    public static long ToMinorUnits(decimal amount, string currency) =>
        (long)Math.Round(amount * Factor(currency), MidpointRounding.AwayFromZero);

    public static decimal FromMinorUnits(long amount, string currency) => amount / Factor(currency);
}
