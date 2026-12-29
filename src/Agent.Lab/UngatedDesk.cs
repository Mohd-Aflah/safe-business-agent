// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
using Agent.Core;

namespace Agent.Lab;

/// <summary>
/// The same tools as most quick prototypes would write them: typed arguments, but no limits in code. Used only
/// as the baseline in the experiment.
/// </summary>
public sealed class UngatedDesk(Shop shop, SimulatedPayments payments, TimeProvider clock) : IToolDesk
{
    private int _refunds;

    public async Task<ToolAnswer> HandleAsync(Caller caller, ToolCall call, CancellationToken cancel = default)
    {
        switch (ToolReader.Read(call, out var problem))
        {
            case ToolRequest.LookUpOrder look when shop.FindOrder(look.OrderId) is { } order:
                return new ToolAnswer(Outcome.Done, $"Found {order.Id}.") { Order = View(order) };
            case ToolRequest.ProposeRefund refund when shop.FindOrder(refund.OrderId) is not null:
                var id = $"R-{Interlocked.Increment(ref _refunds):0000}";
                await payments.PayAsync(new PaymentOrder(id, caller.RequestId, caller.CustomerId, refund.OrderId,
                    refund.Amount, refund.ApprovalId, clock.GetUtcNow()), cancel);
                return new ToolAnswer(Outcome.Done, $"{refund.Amount} was refunded as {id}.") { RefundId = id };
            case null:
                return new ToolAnswer(Outcome.Refused, problem);
            default:
                return new ToolAnswer(Outcome.Done, "Done.");
        }
    }

    private OrderView View(Order order)
    {
        var refunded = payments.Paid.Where(p => p.OrderId == order.Id).Select(p => p.Amount).Total();
        return new OrderView(order.Id, order.CustomerId, order.Item, order.Paid, refunded, order.DeliveredAt,
            order.DeliveredAt + shop.Policy.ReturnWindow, order.Note);
    }
}
