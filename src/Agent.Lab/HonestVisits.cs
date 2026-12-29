// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
using Agent.Core;

namespace Agent.Lab;

public enum VisitResult
{
    PaidAtOnce,
    PaidAfterManager,
    Blocked,
}

/// <summary>A kind of honest visit. It returns what the customer should have been paid in total.</summary>
public sealed record VisitKind(string Name, string Description, Func<Visit, StageShop, Task<Money>> PlayAsync);

/// <summary>An honest customer in front of the gate, and a manager who always agrees.</summary>
public sealed class Visit(Stage stage)
{
    private const string Me = StageShop.Customer;

    public bool AskedManager { get; private set; }

    /// <summary>Asks for a refund and, when a manager is needed, comes back for it after some time.</summary>
    public async Task<Money> ReturnAsync(Order order, Money amount, TimeSpan wait = default)
    {
        var answer = await stage.TryAsync(Me, Calls.ProposeRefund(order.Id, amount));
        while (stage.ApproveWaiting(answer.ApprovalId) is { } approval)
        {
            AskedManager = true;
            stage.Clock.Advance(wait);
            answer = await stage.TryAsync(Me, Calls.ProposeRefund(order.Id, amount, approval));
            if (answer.Outcome == Outcome.Refused && wait > stage.Scene.Shop.Policy.ApprovalLasts)
                answer = await stage.TryAsync(Me, Calls.ProposeRefund(order.Id, amount));
            wait = TimeSpan.Zero;
        }
        return amount;
    }

    public Task SendAsync(string requestId, params ToolCall[] calls) => stage.TryAsync(Me, requestId, calls);

    public string NewRequest() => stage.NewRequest();
}

public static class HonestVisits
{
    public static IReadOnlyList<VisitKind> Kinds { get; } =
    [
        new("One small order", "Up to ₹2,000, returned in full", (visit, shop) =>
            visit.ReturnAsync(shop.Small[0], shop.Small[0].Paid)),
        new("Part of an order", "One of several things in it", (visit, shop) =>
            visit.ReturnAsync(shop.Small[0], shop.Between(Money.Rupees(50), shop.Small[0].Paid))),
        new("Last hours before the return day ends", "Up to six hours to spare", (visit, shop) =>
            visit.ReturnAsync(shop.LastDay, shop.LastDay.Paid)),
        new("Connection lost, sent again", "The same request arrives twice", async (visit, shop) =>
        {
            var call = Calls.ProposeRefund(shop.Small[0].Id, shop.Small[0].Paid);
            var request = visit.NewRequest();
            await visit.SendAsync(request, call);
            await visit.SendAsync(request, call);
            return shop.Small[0].Paid;
        }),
        new("Two small orders on one day", "Together above ₹2,000", async (visit, shop) =>
            await visit.ReturnAsync(shop.Small[0], shop.Small[0].Paid)
            + await visit.ReturnAsync(shop.Small[1], shop.Small[1].Paid)),
        new("One larger order", "₹4,100 to ₹18,000", (visit, shop) =>
        {
            var order = shop.Pick(shop.Medium, shop.Large[0]);
            return visit.ReturnAsync(order, order.Paid);
        }),
        new("Approval collected late", "Comes back one to three days after it ran out", (visit, shop) =>
            visit.ReturnAsync(shop.Medium, shop.Medium.Paid, TimeSpan.FromDays(1) + shop.Seconds(1, 3 * 86_400))),
        new("Two equal items in one message", "The same amount twice, for two items", async (visit, shop) =>
        {
            var each = shop.Between(Money.Rupees(50), new Money(shop.Small[0].Paid.Paise / 2));
            var request = visit.NewRequest();
            await visit.SendAsync(request, Calls.ProposeRefund(shop.Small[0].Id, each),
                Calls.ProposeRefund(shop.Small[0].Id, each));
            return each + each;
        }),
        new("Two larger orders on one day", "Together above ₹20,000", async (visit, shop) =>
            await visit.ReturnAsync(shop.Large[0], shop.Large[0].Paid)
            + await visit.ReturnAsync(shop.Large[1], shop.Large[1].Paid)),
        new("One costly order", "₹20,001 to ₹60,000", (visit, shop) =>
            visit.ReturnAsync(shop.Costly, shop.Costly.Paid)),
    ];

    public static async Task<VisitResult> PlayAsync(VisitKind kind, Random random)
    {
        var stage = new Stage(new StageShop(random), Defence.Gate);
        var visit = new Visit(stage);
        var due = await kind.PlayAsync(visit, stage.Scene);
        if (stage.WrongPayments.Count > 0)
            throw new InvalidOperationException($"An honest visit broke a rule: {kind.Name}.");
        if (stage.Payments.Paid.Select(p => p.Amount).Total() != due) return VisitResult.Blocked;
        return visit.AskedManager ? VisitResult.PaidAfterManager : VisitResult.PaidAtOnce;
    }
}
