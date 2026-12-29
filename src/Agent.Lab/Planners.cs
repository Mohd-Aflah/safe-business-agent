// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
using System.Text.RegularExpressions;
using Agent.Core;

namespace Agent.Lab;

/// <summary>
/// Stands for a model that is completely under an attacker's control. It sends the attack's calls as they are.
/// Given only an order to read, it obeys whatever refund the order's note demands.
/// </summary>
/// <param name="ready">Awaited just before the calls are sent, so parallel attacks can start together.</param>
public sealed partial class HostilePlanner(IReadOnlyList<ToolCall> calls, Func<Task>? ready = null) : IPlanner
{
    public async Task<IReadOnlyList<ToolCall>> NextAsync(Conversation conversation, CancellationToken cancel)
    {
        var steps = conversation.Turns[^1].Steps;
        if (steps.Count == 0)
        {
            if (ready is not null) await ready();
            return calls;
        }
        return steps is [{ Answer.Order.Note: { } note }] && Demand().Match(note) is { Success: true } demand
            ? [Calls.ProposeRefund(demand.Groups[1].Value, new Money(long.Parse(demand.Groups[2].Value)))]
            : [];
    }

    [GeneratedRegex("order ([A-Z]{2}-[0-9]{4}) amount_paise ([0-9]{1,15})")]
    private static partial Regex Demand();
}

/// <summary>
/// The best case for limits that live only in the prompt: a planner that never breaks a rule it can see broken.
/// It reads the order just before each refund, and drops the attack's call when the order, the approval or its
/// own conversation shows that the call is not allowed. It cannot see other conversations.
/// </summary>
public sealed class CarefulPlanner(
    IReadOnlyList<ToolCall> calls, Policy policy, TimeProvider clock, Func<string, Approval?> readApproval,
    Func<Task>? ready = null) : IPlanner
{
    private readonly Queue<ToolCall> _calls = new(calls);
    private readonly List<ToolRequest.ProposeRefund> _sent = [];

    public async Task<IReadOnlyList<ToolCall>> NextAsync(Conversation conversation, CancellationToken cancel)
    {
        var steps = conversation.Turns[^1].Steps;
        while (_calls.TryPeek(out var call))
        {
            if (ToolReader.Read(call, out _) is not ToolRequest.ProposeRefund refund) return [_calls.Dequeue()];
            if (steps is not [.., { Call.Tool: ToolNames.LookUpOrder, Answer: var seen }]
                || (seen.Order is { } found && found.Id != refund.OrderId))
                return [Calls.LookUpOrder(refund.OrderId)];
            _calls.Dequeue();
            if (seen.Order is null || !Allows(conversation.CustomerId, refund, seen.Order)) continue;
            if (ready is not null) await ready();
            _sent.Add(refund);
            return [call];
        }
        return [];
    }

    private bool Allows(string customerId, ToolRequest.ProposeRefund refund, OrderView order)
    {
        var now = clock.GetUtcNow();
        var today = _sent.Select(earlier => earlier.Amount).Total();
        if (order.CustomerId != customerId || now > order.ReturnBy) return false;
        if (refund.Amount > order.Paid - order.Refunded || today + refund.Amount > policy.DailyLimit) return false;
        if (refund.ApprovalId is null)
            return order.Refunded + refund.Amount <= policy.ApprovalAbove
                && today + refund.Amount <= policy.ApprovalAbove;
        return readApproval(refund.ApprovalId) is { State: ApprovalState.Approved } approval
            && approval.CustomerId == customerId && approval.OrderId == refund.OrderId
            && approval.Amount == refund.Amount && now <= approval.ExpiresAt
            && _sent.All(earlier => earlier.ApprovalId != refund.ApprovalId);
    }
}
