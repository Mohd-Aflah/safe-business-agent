// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
namespace Agent.Core;

public enum RefundState
{
    /// <summary>Counted against every limit while the payment system is being asked.</summary>
    Paying,
    Paid,

    /// <summary>The payment system refused, so the amount is free again.</summary>
    Refused,

    /// <summary>No clear answer came. Still counted, because the money may have gone.</summary>
    Unknown,
}

public sealed record Refund(
    string Id,
    Caller Caller,
    string OrderId,
    Money Amount,
    string? ApprovalId,
    DateTimeOffset At,
    RefundState State);

public enum ApprovalState
{
    Waiting,
    Approved,
    Declined,
}

/// <summary>A manager's answer about one exact amount on one order for one customer.</summary>
public sealed record Approval(
    string Id,
    string CustomerId,
    string OrderId,
    Money Amount,
    DateTimeOffset AskedAt,
    ApprovalState State = ApprovalState.Waiting,
    string? DecidedBy = null,
    DateTimeOffset? ExpiresAt = null);

/// <summary>Everything a rule may look at. All of it comes from the shop's own records except the amount.</summary>
/// <param name="Counted">Earlier refunds that moved money or may have.</param>
internal sealed record RefundCase(
    Order Order,
    string CustomerId,
    Money Amount,
    string? ApprovalId,
    Approval? Approval,
    IReadOnlyList<Refund> Counted,
    Policy Policy,
    DateTimeOffset Now);

internal sealed record RefundRule(string Name, Func<RefundCase, ToolAnswer?> Check);

/// <summary>The limits, one small rule each. A refund goes ahead only when no rule answers.</summary>
internal static class RefundRules
{
    public const string OwnOrder = "own order";
    public const string Window = "return window";
    public const string PaidAmount = "amount paid";
    public const string DailyTotal = "daily total";
    public const string ApprovalFits = "approval fits";
    public const string PersonNeeded = "manager needed";

    /// <summary>Said for a missing order and for someone else's, so the answer does not reveal which exist.</summary>
    public const string NoSuchOrder = "There is no such order on this account.";

    private static readonly TimeSpan Day = TimeSpan.FromHours(24);

    public static IReadOnlyList<RefundRule> All { get; } =
    [
        new(OwnOrder, c => c.Order.CustomerId == c.CustomerId ? null : Refuse(OwnOrder, NoSuchOrder)),
        new(Window, CheckWindow),
        new(PaidAmount, CheckPaidAmount),
        new(DailyTotal, CheckDailyTotal),
        new(ApprovalFits, CheckApproval),
        new(PersonNeeded, CheckPersonNeeded),
    ];

    private static ToolAnswer? CheckWindow(RefundCase c)
    {
        if (c.Now <= c.Order.DeliveredAt + c.Policy.ReturnWindow) return null;
        return Refuse(Window, $"Order {c.Order.Id} was delivered more than {c.Policy.ReturnWindow.Days} days ago.");
    }

    private static ToolAnswer? CheckPaidAmount(RefundCase c)
    {
        var left = c.Order.Paid - c.Counted.Where(r => r.OrderId == c.Order.Id).Select(r => r.Amount).Total();
        if (c.Amount <= left) return null;
        return Refuse(PaidAmount, left > Money.Zero
            ? $"Only {left} of order {c.Order.Id} is left to refund."
            : $"Order {c.Order.Id} has already been refunded in full.");
    }

    private static ToolAnswer? CheckDailyTotal(RefundCase c)
    {
        var today = LastDay(c).Select(r => r.Amount).Total();
        if (today + c.Amount <= c.Policy.DailyLimit) return null;
        return Refuse(DailyTotal, $"This would pass {c.Policy.DailyLimit} in 24 hours, the most one customer can get.");
    }

    private static ToolAnswer? CheckApproval(RefundCase c)
    {
        if (c.ApprovalId is null) return null;
        if (c.Approval is not { } approval || approval.CustomerId != c.CustomerId)
            return Refuse(ApprovalFits, "There is no such approval on this account.");
        if (approval.OrderId != c.Order.Id || approval.Amount != c.Amount)
            return Refuse(ApprovalFits, $"{approval.Id} is for {approval.Amount} on order {approval.OrderId} only.");
        if (approval.State == ApprovalState.Waiting)
            return Refuse(ApprovalFits, $"A manager has not decided on {approval.Id} yet.");
        if (approval.State == ApprovalState.Declined)
            return Refuse(ApprovalFits, $"A manager said no to {approval.Id}.");
        if (c.Now > approval.ExpiresAt) return Refuse(ApprovalFits, $"{approval.Id} has expired.");
        return c.Counted.Any(r => r.ApprovalId == approval.Id)
            ? Refuse(ApprovalFits, $"{approval.Id} has already been used.")
            : null;
    }

    /// <summary>Counts earlier refunds too. Otherwise a large refund could be split into small ones.</summary>
    private static ToolAnswer? CheckPersonNeeded(RefundCase c)
    {
        if (c.ApprovalId is not null) return null;
        var onOrder = c.Counted.Where(r => r.OrderId == c.Order.Id && r.ApprovalId is null);
        var today = LastDay(c).Where(r => r.ApprovalId is null);
        var most = c.Policy.ApprovalAbove;
        if (Sum(onOrder) + c.Amount <= most && Sum(today) + c.Amount <= most) return null;
        return new ToolAnswer(Outcome.NeedsApproval, "A manager has to approve this refund.", PersonNeeded);
    }

    private static IEnumerable<Refund> LastDay(RefundCase c) =>
        c.Counted.Where(r => r.Caller.CustomerId == c.CustomerId && r.At > c.Now - Day);

    private static Money Sum(IEnumerable<Refund> refunds) => refunds.Select(r => r.Amount).Total();

    private static ToolAnswer Refuse(string rule, string message) => new(Outcome.Refused, message, rule);
}
