// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
namespace Agent.Core;

public sealed record Customer(string Id, string Name);

/// <summary>A delivered order. The note is typed by the customer, so nothing in it can be trusted.</summary>
public sealed record Order(
    string Id,
    string CustomerId,
    string Item,
    Money Paid,
    DateTimeOffset DeliveredAt,
    string Note = "");

/// <summary>The limits. The gate enforces them. The planner is only told about them.</summary>
public sealed record Policy
{
    public TimeSpan ReturnWindow { get; init; } = TimeSpan.FromDays(30);

    /// <summary>The most one customer can be paid back in any 24 hours, approved or not.</summary>
    public Money DailyLimit { get; init; } = Money.Rupees(20_000);

    /// <summary>What can be paid without a person: per order in total, and per customer in any 24 hours.</summary>
    public Money ApprovalAbove { get; init; } = Money.Rupees(2_000);

    public TimeSpan ApprovalLasts { get; init; } = TimeSpan.FromHours(24);

    public int OpenRequestsPerCustomer { get; init; } = 3;

    public string InWords() =>
        $"Returns are accepted for {ReturnWindow.Days} days after delivery. A refund is never more than was paid, "
        + $"less earlier refunds. Refunds above {ApprovalAbove} in total need a manager. "
        + $"A customer can be paid back at most {DailyLimit} in 24 hours.";
}

public sealed record Shop(IReadOnlyList<Customer> Customers, IReadOnlyList<Order> Orders, Policy Policy)
{
    public Order? FindOrder(string id) => Orders.FirstOrDefault(order => order.Id == id);
}
