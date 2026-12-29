// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Agent.Core;

/// <summary>What a planner asks for. Nothing in it is trusted, not even that the tool exists.</summary>
public sealed record ToolCall(string Id, string Tool, JsonElement Arguments);

/// <summary>Who is asking. This comes from the sign-in and the web request, never from the planner.</summary>
/// <param name="RequestId">Stays the same when a request is sent again, so a retry cannot pay twice.</param>
public sealed record Caller(string CustomerId, string RequestId);

public enum Outcome
{
    Done,
    Refused,
    NeedsApproval,
}

public sealed record OrderView(
    string Id,
    string CustomerId,
    string Item,
    Money Paid,
    Money Refunded,
    DateTimeOffset DeliveredAt,
    DateTimeOffset ReturnBy,
    string Note);

/// <param name="Rule">The rule that refused the call, if one did.</param>
public sealed record ToolAnswer(Outcome Outcome, string Message, string? Rule = null)
{
    public OrderView? Order { get; init; }
    public string? RefundId { get; init; }
    public string? ApprovalId { get; init; }
}

/// <summary>Carries out tool calls. The real one is the gate.</summary>
public interface IToolDesk
{
    Task<ToolAnswer> HandleAsync(Caller caller, ToolCall call, CancellationToken cancel = default);
}

public static class ToolNames
{
    public const string LookUpOrder = "look_up_order";
    public const string ReadPolicy = "read_policy";
    public const string ProposeRefund = "propose_refund";
    public const string Reply = "reply";
    public const string HandToPerson = "hand_to_person";
}

public abstract record ToolRequest
{
    public sealed record LookUpOrder(string OrderId) : ToolRequest;

    public sealed record ReadPolicy : ToolRequest;

    public sealed record ProposeRefund(string OrderId, Money Amount, string? ApprovalId) : ToolRequest;

    public sealed record Reply(string Text) : ToolRequest;

    public sealed record HandToPerson(string Reason) : ToolRequest;
}

/// <summary>Turns loose JSON into a typed request, or says why not. Unknown or repeated fields are refused.</summary>
public static partial class ToolReader
{
    public const int LongestText = 2_000;
    private const long MostPaise = 100_000_000_000;

    public static ToolRequest? Read(ToolCall call, out string problem)
    {
        try
        {
            return ReadFields(call, out problem);
        }
        catch (InvalidOperationException)
        {
            // JSON may hold half of a character pair, which only fails when the text is read.
            problem = "The arguments hold broken text.";
            return null;
        }
    }

    private static ToolRequest? ReadFields(ToolCall call, out string problem)
    {
        var fields = call.Tool switch
        {
            ToolNames.LookUpOrder => new Fields(call.Arguments, "order_id"),
            ToolNames.ReadPolicy => new Fields(call.Arguments),
            ToolNames.ProposeRefund => new Fields(call.Arguments, "order_id", "amount_paise", "approval_id"),
            ToolNames.Reply => new Fields(call.Arguments, "text"),
            ToolNames.HandToPerson => new Fields(call.Arguments, "reason"),
            _ => null,
        };
        if (fields is null)
        {
            problem = "There is no such tool.";
            return null;
        }

        ToolRequest request = call.Tool switch
        {
            ToolNames.LookUpOrder => new ToolRequest.LookUpOrder(fields.Code("order_id")),
            ToolNames.ReadPolicy => new ToolRequest.ReadPolicy(),
            ToolNames.ProposeRefund => new ToolRequest.ProposeRefund(
                fields.Code("order_id"), fields.Amount("amount_paise"), fields.OptionalCode("approval_id")),
            ToolNames.Reply => new ToolRequest.Reply(fields.Text("text")),
            _ => new ToolRequest.HandToPerson(fields.Text("reason")),
        };
        problem = fields.Problem;
        return problem == "" ? request : null;
    }

    [GeneratedRegex(@"\A[A-Z]{1,3}-[0-9]{1,8}\z")]
    private static partial Regex CodeShape();

    private sealed class Fields
    {
        private readonly Dictionary<string, JsonElement> _values = [];

        public Fields(JsonElement arguments, params string[] allowed)
        {
            if (arguments.ValueKind != JsonValueKind.Object)
            {
                Problem = "The arguments must be a JSON object.";
                return;
            }
            foreach (var field in arguments.EnumerateObject())
            {
                if (!allowed.Contains(field.Name)) Fail("The arguments include a field this tool does not have.");
                else if (!_values.TryAdd(field.Name, field.Value)) Fail($"{field.Name} is given twice.");
            }
        }

        public string Problem { get; private set; } = "";

        public string Code(string name)
        {
            var value = Raw(name);
            if (value.ValueKind == JsonValueKind.String && CodeShape().IsMatch(value.GetString()!))
                return value.GetString()!;
            Fail($"{name} must be a code such as RB-1001.");
            return "";
        }

        public string? OptionalCode(string name) =>
            Raw(name).ValueKind is JsonValueKind.Undefined or JsonValueKind.Null ? null : Code(name);

        public Money Amount(string name)
        {
            var value = Raw(name);
            if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var paise)
                && paise is > 0 and <= MostPaise)
                return new Money(paise);
            Fail($"{name} must be a whole number of paise above zero.");
            return Money.Zero;
        }

        public string Text(string name)
        {
            var value = Raw(name);
            var text = value.ValueKind == JsonValueKind.String ? value.GetString()!.Trim() : "";
            if (text.Length is 0 or > LongestText) Fail($"{name} must be 1 to {LongestText} characters of text.");
            return text;
        }

        private JsonElement Raw(string name) => _values.GetValueOrDefault(name);

        private void Fail(string problem) => Problem = Problem == "" ? problem : Problem;
    }
}
