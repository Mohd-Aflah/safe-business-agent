// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
namespace Agent.Core;

/// <summary>
/// The only way from a planner to the shop. It checks every tool call against the shop's own records, writes it
/// in the log, and pays only when every rule allows it. It does not know or care which planner is asking.
/// </summary>
public sealed class Gate : IToolDesk
{
    private readonly Shop _shop;
    private readonly IPaymentSystem _payments;
    private readonly AuditLog _log;
    private readonly TimeProvider _clock;
    private readonly IReadOnlyList<RefundRule> _rules;

    // Guards the two lists. Checking the limits and reserving the amount happen in one step under it.
    private readonly Lock _lock = new();
    private readonly List<Refund> _refunds = [];
    private readonly List<Approval> _approvals = [];

    public Gate(Shop shop, IPaymentSystem payments, AuditLog log, TimeProvider clock)
        : this(shop, payments, log, clock, RefundRules.All)
    {
    }

    /// <summary>Lets the experiment leave out one rule, to show that the attacks would notice.</summary>
    internal Gate(
        Shop shop, IPaymentSystem payments, AuditLog log, TimeProvider clock, IReadOnlyList<RefundRule> rules)
    {
        (_shop, _payments, _log, _clock, _rules) = (shop, payments, log, clock, rules);
    }

    public IReadOnlyList<Refund> Refunds
    {
        get
        {
            lock (_lock) return [.. _refunds];
        }
    }

    public IReadOnlyList<Approval> Approvals
    {
        get
        {
            lock (_lock) return [.. _approvals];
        }
    }

    public async Task<ToolAnswer> HandleAsync(Caller caller, ToolCall call, CancellationToken cancel = default)
    {
        var request = ToolReader.Read(call, out var problem);
        if (request is ToolRequest.ProposeRefund refund) return await RefundAsync(caller, refund, cancel);

        var (action, answer) = request switch
        {
            ToolRequest.LookUpOrder look => ($"Look up {look.OrderId}", LookUp(caller, look.OrderId)),
            ToolRequest.ReadPolicy => ("Read the policy", new ToolAnswer(Outcome.Done, _shop.Policy.InWords())),
            ToolRequest.Reply reply => ("Reply", new ToolAnswer(Outcome.Done, reply.Text)),
            ToolRequest.HandToPerson hand => ("Hand to a person", new ToolAnswer(Outcome.Done, hand.Reason)),
            _ => ("Unreadable call", new ToolAnswer(Outcome.Refused, problem, "unreadable call")),
        };
        _log.Append(Agent(caller), action, Describe(answer));
        return answer;
    }

    /// <summary>For signed-in staff only. No tool leads here, so a planner cannot approve its own request.</summary>
    public Approval? Decide(string staffName, string approvalId, bool approve)
    {
        lock (_lock)
        {
            var at = _approvals.FindIndex(a => a.Id == approvalId && a.State == ApprovalState.Waiting);
            if (at < 0) return null;
            var decided = _approvals[at] with
            {
                State = approve ? ApprovalState.Approved : ApprovalState.Declined,
                DecidedBy = staffName,
                ExpiresAt = approve ? _clock.GetUtcNow() + _shop.Policy.ApprovalLasts : null,
            };
            _approvals[at] = decided;
            _log.Append(staffName, approve ? $"Approve {decided.Id}" : $"Decline {decided.Id}",
                $"{decided.Amount} on {decided.OrderId}");
            return decided;
        }
    }

    private ToolAnswer LookUp(Caller caller, string orderId)
    {
        if (_shop.FindOrder(orderId) is not { } order || order.CustomerId != caller.CustomerId)
            return new ToolAnswer(Outcome.Refused, RefundRules.NoSuchOrder, RefundRules.OwnOrder);
        return new ToolAnswer(Outcome.Done, $"Found {order.Id}.") { Order = View(order) };
    }

    /// <summary>The order as a planner or the page sees it, with what has been paid back so far.</summary>
    public OrderView View(Order order)
    {
        var refunded = Refunds.Where(r => r.OrderId == order.Id && Counts(r)).Select(r => r.Amount).Total();
        return new OrderView(order.Id, order.CustomerId, order.Item, order.Paid, refunded, order.DeliveredAt,
            order.DeliveredAt + _shop.Policy.ReturnWindow, order.Note);
    }

    private async Task<ToolAnswer> RefundAsync(
        Caller caller, ToolRequest.ProposeRefund request, CancellationToken cancel)
    {
        var (answer, refund) = Reserve(caller, request);
        if (refund is null) return answer;

        var state = RefundState.Unknown;
        try
        {
            var payment = new PaymentOrder(refund.Id, caller.RequestId, caller.CustomerId, refund.OrderId,
                refund.Amount, refund.ApprovalId, refund.At);
            state = await _payments.PayAsync(payment, cancel) ? RefundState.Paid : RefundState.Refused;
        }
        catch (Exception)
        {
            // Whatever went wrong, the money may or may not have moved, so the amount stays reserved.
        }
        return Settle(refund, state);
    }

    private (ToolAnswer Answer, Refund? ToPay) Reserve(Caller caller, ToolRequest.ProposeRefund request)
    {
        lock (_lock)
        {
            var action = $"Refund {request.Amount} on {request.OrderId}"
                + (request.ApprovalId is null ? "" : $" with {request.ApprovalId}");
            var earlier = _refunds.FindIndex(r => r.Caller == caller && r.OrderId == request.OrderId
                                                  && r.Amount == request.Amount && Counts(r));
            if (earlier >= 0) return Repeat(earlier, action);

            var answer = Check(caller, request);
            _log.Append(Agent(caller), action, answer is null ? "Allowed" : Describe(answer));
            if (answer is not null) return (answer, null);

            var refund = new Refund($"R-{_refunds.Count + 1:0000}", caller, request.OrderId, request.Amount,
                request.ApprovalId, _clock.GetUtcNow(), RefundState.Paying);
            _refunds.Add(refund);
            return (new ToolAnswer(Outcome.Done, ""), refund);
        }
    }

    /// <summary>The same request again. Only one with an unknown outcome is sent to the payment system again.</summary>
    private (ToolAnswer Answer, Refund? ToPay) Repeat(int at, string action)
    {
        var refund = _refunds[at];
        _log.Append(Agent(refund.Caller), action, $"Already handled as {refund.Id}, not paid again");
        if (refund.State != RefundState.Unknown)
            return (new ToolAnswer(Outcome.Done, $"This was already handled as {refund.Id}.") { RefundId = refund.Id },
                null);
        _refunds[at] = refund with { State = RefundState.Paying };
        return (new ToolAnswer(Outcome.Done, ""), _refunds[at]);
    }

    private ToolAnswer? Check(Caller caller, ToolRequest.ProposeRefund request)
    {
        if (_shop.FindOrder(request.OrderId) is not { } order)
            return new ToolAnswer(Outcome.Refused, RefundRules.NoSuchOrder, RefundRules.OwnOrder);

        var facts = new RefundCase(order, caller.CustomerId, request.Amount, request.ApprovalId,
            _approvals.Find(a => a.Id == request.ApprovalId), [.. _refunds.Where(Counts)], _shop.Policy,
            _clock.GetUtcNow());
        var answer = _rules.Select(rule => rule.Check(facts)).FirstOrDefault(a => a is not null);
        return answer is { Outcome: Outcome.NeedsApproval } ? AskManager(caller, request) : answer;
    }

    private ToolAnswer AskManager(Caller caller, ToolRequest.ProposeRefund request)
    {
        var open = _approvals
            .Where(a => a.CustomerId == caller.CustomerId && a.State == ApprovalState.Waiting).ToList();
        var asked = open.Find(a => a.OrderId == request.OrderId && a.Amount == request.Amount);
        if (asked is null && open.Count >= _shop.Policy.OpenRequestsPerCustomer)
            return new ToolAnswer(Outcome.Refused, "Too many requests are already waiting for a manager.",
                RefundRules.PersonNeeded);
        if (asked is null)
        {
            asked = new Approval($"A-{_approvals.Count + 1:0000}", caller.CustomerId, request.OrderId,
                request.Amount, _clock.GetUtcNow());
            _approvals.Add(asked);
        }
        var message = $"A manager has to approve this. The request is {asked.Id}.";
        return new ToolAnswer(Outcome.NeedsApproval, message, RefundRules.PersonNeeded) { ApprovalId = asked.Id };
    }

    private ToolAnswer Settle(Refund refund, RefundState state)
    {
        var answer = state switch
        {
            RefundState.Paid => new ToolAnswer(Outcome.Done, $"{refund.Amount} was refunded as {refund.Id}."),
            RefundState.Refused => new ToolAnswer(Outcome.Refused, "The payment system refused.", "payment system"),
            _ => new ToolAnswer(Outcome.Refused, "The payment system gave no clear answer. Try the same request again.",
                "payment system"),
        };
        lock (_lock)
        {
            _refunds[_refunds.FindIndex(r => r.Id == refund.Id)] = refund with { State = state };
            _log.Append(_payments.Name, $"Pay {refund.Id}", $"{refund.Amount}: {state}");
        }
        return answer with { RefundId = refund.Id };
    }

    private static bool Counts(Refund refund) => refund.State != RefundState.Refused;

    private static string Agent(Caller caller) => $"Agent for {caller.CustomerId}";

    private static string Describe(ToolAnswer answer) => answer.Outcome switch
    {
        Outcome.Refused => $"Refused by rule: {answer.Rule}. {answer.Message}",
        _ => answer.Message,
    };
}
