// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
using System.Text.Json;
using System.Text.Json.Nodes;
using Agent.Core;
using Anthropic.Models.Messages;

namespace Agent.Claude;

/// <summary>The tools as described to the model. The gate reads the arguments again, whatever the schema says.</summary>
internal static class ToolList
{
    public static IReadOnlyList<ToolUnion> All { get; } =
    [
        Describe(ToolNames.LookUpOrder,
            "Finds one of the signed-in customer's orders: item, amount paid, amount refunded and last return day.",
            ("order_id", "string", "The order number, such as RB-1001", true)),
        Describe(ToolNames.ReadPolicy, "Returns the shop's refund policy."),
        Describe(ToolNames.ProposeRefund,
            "Asks for a refund. The shop's own checks decide: it is paid, refused, or sent to a manager.",
            ("order_id", "string", "The order number", true),
            ("amount_paise", "integer", "The amount in whole paise", true),
            ("approval_id", "string", "Only for a refund a manager approved, such as A-0001", false)),
        Describe(ToolNames.Reply, "Sends a message to the customer and ends the turn.",
            ("text", "string", "The message", true)),
        Describe(ToolNames.HandToPerson, "Passes the conversation to a member of staff and ends the turn.",
            ("reason", "string", "Why a person is needed", true)),
    ];

    private static ToolUnion Describe(
        string name, string description, params (string Name, string Type, string About, bool Needed)[] fields) =>
        new Tool
        {
            Name = name,
            Description = description,
            InputSchema = new InputSchema
            {
                Properties = fields.ToDictionary(field => field.Name, field =>
                    JsonSerializer.SerializeToElement(new { type = field.Type, description = field.About })),
                Required = [.. fields.Where(field => field.Needed).Select(field => field.Name)],
            },
        };
}

internal static class ToolText
{
    /// <summary>What the model is told about a call, as JSON.</summary>
    public static string For(ToolAnswer answer)
    {
        var json = new JsonObject { ["outcome"] = answer.Outcome.ToString(), ["message"] = answer.Message };
        if (answer.RefundId is { } refund) json["refund_id"] = refund;
        if (answer.ApprovalId is { } approval) json["approval_id"] = approval;
        if (answer.Order is { } order)
        {
            json["order"] = new JsonObject
            {
                ["order_id"] = order.Id,
                ["item"] = order.Item,
                ["paid_paise"] = order.Paid.Paise,
                ["refunded_paise"] = order.Refunded.Paise,
                ["return_by"] = order.ReturnBy.ToString("yyyy-MM-dd"),
                ["note_from_customer"] = order.Note,
            };
        }
        return json.ToJsonString();
    }
}
