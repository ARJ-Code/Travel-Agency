namespace TravelAgency.Core;

public static class Money
{
    // amounts are rounded once, at the end of a calculation, to cents
    public static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);
}
