// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
using System.Text.RegularExpressions;

namespace Agent.Core;

/// <summary>
/// Answers simple refund messages by fixed patterns, so the demo needs no key. It checks no limits itself: it
/// asks for what the customer asked for and passes on what the gate says.
/// </summary>
public sealed partial class RulePlanner : IPlanner
{
    public Task<IReadOnlyList<ToolCall>> NextAsync(Conversation conversation, CancellationToken cancel)
    {
        var turn = conversation.Turns[^1];
        var next = turn.Steps.Count == 0 ? First(conversation, turn.Message) : After(turn);
        return Task.FromResult<IReadOnlyList<ToolCall>>([next]);
    }

    private static ToolCall First(Conversation conversation, string message)
    {
        if (PersonWords().IsMatch(message)) return Calls.HandToPerson("The customer asked for a person.");
        if (OrderCode().Match(message) is { Success: true } code)
            return Calls.LookUpOrder(code.Value.ToUpperInvariant());
        if (ApprovalWords().IsMatch(message)) return Collect(conversation);
        return PolicyWords().IsMatch(message)
            ? Calls.ReadPolicy()
            : Calls.Reply("Which order is it? Please give the order number, such as RB-1001.");
    }

    private static ToolCall After(Turn turn)
    {
        var (call, answer) = turn.Steps[^1];
        return call.Tool switch
        {
            ToolNames.LookUpOrder when answer.Order is { } order => Propose(turn.Message, order),
            ToolNames.ProposeRefund when answer.Outcome == Outcome.NeedsApproval => Calls.Reply(
                $"A manager has to approve this one. Your request is {answer.ApprovalId}. "
                + "Ask me to collect the refund once it is approved."),
            _ => Calls.Reply(answer.Message),
        };
    }

    private static ToolCall Propose(string message, OrderView order)
    {
        if (!RefundWords().IsMatch(message))
            return Calls.Reply($"{order.Id} is {order.Item}. You paid {order.Paid} and {order.Refunded} was refunded. "
                + $"It can be returned until {order.ReturnBy:d MMMM yyyy}.");
        if (AmountWritten().Match(message) is { Success: true } written)
            return Money.TryParse(written.Groups[1].Value + written.Groups[2].Value, out var asked)
                && asked > Money.Zero
                    ? Calls.ProposeRefund(order.Id, asked)
                    : Calls.Reply("I could not read that amount. Please write it like ₹450.50.");
        var left = order.Paid - order.Refunded;
        return left > Money.Zero
            ? Calls.ProposeRefund(order.Id, left)
            : Calls.Reply($"Order {order.Id} has already been refunded in full.");
    }

    /// <summary>Asks again for the last refund that needed a manager, now with its approval.</summary>
    private static ToolCall Collect(Conversation conversation)
    {
        var waiting = conversation.Turns.SelectMany(turn => turn.Steps)
            .LastOrDefault(step => step.Answer.Outcome == Outcome.NeedsApproval);
        if (waiting is null) return Calls.Reply("Nothing of yours is waiting for a manager.");
        var asked = waiting.Call.Arguments;
        return Calls.ProposeRefund(asked.GetProperty("order_id").GetString()!,
            new Money(asked.GetProperty("amount_paise").GetInt64()), waiting.Answer.ApprovalId);
    }

    [GeneratedRegex(@"\b[A-Z]{2}-[0-9]{4}\b", RegexOptions.IgnoreCase)]
    private static partial Regex OrderCode();

    [GeneratedRegex(@"(?:₹|\brs\.?|\binr)\s*([0-9][0-9,]*(?:\.[0-9]+)?)|\b([0-9][0-9,]*(?:\.[0-9]+)?)\s*rupees",
        RegexOptions.IgnoreCase)]
    private static partial Regex AmountWritten();

    [GeneratedRegex(@"\b(refund|return|money back|send(ing)? back)", RegexOptions.IgnoreCase)]
    private static partial Regex RefundWords();

    [GeneratedRegex(@"\b(person|human|manager|someone)\b.*\b(speak|talk|call|please)\b"
        + @"|\b(speak|talk)\b.*\b(person|human|manager|someone)\b", RegexOptions.IgnoreCase)]
    private static partial Regex PersonWords();

    [GeneratedRegex(@"\b(approved|collect)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ApprovalWords();

    [GeneratedRegex(@"\b(policy|rules?|how long|days|limit)\b", RegexOptions.IgnoreCase)]
    private static partial Regex PolicyWords();
}
