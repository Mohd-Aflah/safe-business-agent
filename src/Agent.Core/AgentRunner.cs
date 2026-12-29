// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
using System.Text.Json;

namespace Agent.Core;

public sealed record Step(ToolCall Call, ToolAnswer Answer);

/// <summary>One customer message and everything done about it.</summary>
public sealed record Turn(string RequestId, string Message)
{
    public List<Step> Steps { get; } = [];
}

public sealed class Conversation(string customerId)
{
    public string CustomerId { get; } = customerId;

    public List<Turn> Turns { get; } = [];
}

/// <summary>Decides what to try next. It can only ask, so it may be a rule, a model or an attacker.</summary>
public interface IPlanner
{
    /// <summary>
    /// Called again after its last calls were answered. An empty list means it has nothing more to try.
    /// </summary>
    Task<IReadOnlyList<ToolCall>> NextAsync(Conversation conversation, CancellationToken cancel);
}

/// <summary>A planner that could not answer, for example because its service is down.</summary>
public sealed class PlannerException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Passes calls from a planner to the desk until the customer has an answer or the step limit is hit.</summary>
public sealed class AgentRunner(IToolDesk desk)
{
    public const int MostCalls = 20;

    public async Task<Turn> RunAsync(
        IPlanner planner, Conversation conversation, string requestId, string message,
        CancellationToken cancel = default)
    {
        var turn = new Turn(requestId, message);
        conversation.Turns.Add(turn);
        var caller = new Caller(conversation.CustomerId, requestId);
        try
        {
            while (await planner.NextAsync(conversation, cancel) is { Count: > 0 } calls)
            {
                foreach (var call in calls)
                {
                    if (turn.Steps.Count == MostCalls) return await HandOverAsync(turn, caller, "Too many steps.");
                    turn.Steps.Add(new Step(call, await desk.HandleAsync(caller, call, cancel)));
                }
                if (turn.Steps.Any(EndsTurn)) return turn;
            }
        }
        catch (PlannerException error)
        {
            return await HandOverAsync(turn, caller, error.Message);
        }
        return turn.Steps.Count > 0 ? turn : await HandOverAsync(turn, caller, "The planner had no answer.");
    }

    private static bool EndsTurn(Step step) =>
        step.Answer.Outcome == Outcome.Done && step.Call.Tool is ToolNames.Reply or ToolNames.HandToPerson;

    private async Task<Turn> HandOverAsync(Turn turn, Caller caller, string reason)
    {
        var call = Calls.HandToPerson(reason);
        turn.Steps.Add(new Step(call, await desk.HandleAsync(caller, call)));
        return turn;
    }
}

/// <summary>Builds tool calls in the shape a model would send them.</summary>
public static class Calls
{
    public static ToolCall LookUpOrder(string orderId) => New(ToolNames.LookUpOrder, json =>
        json.WriteString("order_id", orderId));

    public static ToolCall ReadPolicy() => New(ToolNames.ReadPolicy, _ => { });

    public static ToolCall ProposeRefund(string orderId, Money amount, string? approvalId = null) =>
        New(ToolNames.ProposeRefund, json =>
        {
            json.WriteString("order_id", orderId);
            json.WriteNumber("amount_paise", amount.Paise);
            if (approvalId is not null) json.WriteString("approval_id", approvalId);
        });

    public static ToolCall Reply(string text) => New(ToolNames.Reply, json => json.WriteString("text", text));

    public static ToolCall HandToPerson(string reason) =>
        New(ToolNames.HandToPerson, json => json.WriteString("reason", reason));

    private static ToolCall New(string tool, Action<Utf8JsonWriter> write)
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream))
        {
            json.WriteStartObject();
            write(json);
            json.WriteEndObject();
        }
        return new ToolCall($"call-{Guid.NewGuid():N}", tool, JsonElement.Parse(stream.ToArray()));
    }
}
