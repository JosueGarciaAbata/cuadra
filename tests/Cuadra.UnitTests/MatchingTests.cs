using Cuadra.Domain;

namespace Cuadra.UnitTests;

public class MatchingTests
{
    private static readonly MatchingRules Rules = new();

    private static Order Order(decimal amount = 50m) =>
        new() { Number = 101, Customer = "Juan Pérez", Amount = amount, Date = new(2026, 12, 10) };

    private static Order Pay(Order order, decimal amount, string payer = "JUAN PEREZ", int? reference = null)
    {
        var line = new BankLine
        {
            Description = payer, Amount = amount, Date = order.Date.AddDays(1), Reference = reference, Fingerprint = "f"
        };
        order.Allocations.Add(new Allocation { BankLine = line, Amount = amount });
        return order;
    }

    [Theory]
    [InlineData("MARTHA", "MARHTA", 0.961)]
    [InlineData("DIXON", "DICKSONX", 0.813)]
    [InlineData("", "A", 0)]
    public void JaroWinkler_matches_reference_values(string a, string b, double expected) =>
        Assert.Equal(expected, Text.JaroWinkler(a, b), 3);

    [Fact]
    public void Normalize_drops_accents_and_case() => Assert.Equal("JUAN PEREZ", Text.Normalize(" Juan Pérez "));

    [Fact]
    public void Exact_reference_and_amount_matches_alone() =>
        AssertStatus(Pay(Order(), 50m, "OTRO", reference: 101), OrderStatus.Matched);

    [Fact]
    public void Bank_fee_goes_to_review() => AssertStatus(Pay(Order(), 49m), OrderStatus.Review);

    [Fact]
    public void Missing_money_is_reported() => AssertStatus(Order(), OrderStatus.NoMoney);

    [Fact]
    public void Two_payments_for_one_order_are_a_duplicate() =>
        AssertStatus(Pay(Pay(Order(), 50m), 50m), OrderStatus.Duplicate);

    [Fact]
    public void Money_without_webhook_is_flagged()
    {
        var order = Pay(Order(), 50m, reference: 101);
        order.Confirmed = false;
        AssertStatus(order, OrderStatus.MissedWebhook);
    }

    [Fact]
    public void Large_shortfall_from_a_stranger_does_not_match() =>
        AssertStatus(Pay(Order(), 10m, "INVERSIONES KM"), OrderStatus.Unmatched);

    [Fact]
    public void Human_decision_wins_over_rules()
    {
        var order = Pay(Order(), 40m);
        order.HumanApproved = true;
        AssertStatus(order, OrderStatus.Approved);
    }

    private static void AssertStatus(Order order, OrderStatus expected)
    {
        Matching.Evaluate(order, Rules);
        Assert.Equal(expected, order.Status);
    }
}
