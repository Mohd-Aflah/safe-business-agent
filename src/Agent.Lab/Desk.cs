// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
using System.Text.Json;
using System.Text.Json.Serialization;
using Agent.Core;

namespace Agent.Lab;

public sealed record CustomerView(
    Customer Customer, string Policy, IReadOnlyList<OrderView> Orders, IReadOnlyList<Turn> Turns);

public sealed record StaffView(
    IReadOnlyList<Customer> Customers, IReadOnlyList<Approval> Approvals, IReadOnlyList<LogEntry> Log,
    LogVerdict Verdict);

/// <summary>
/// The demo shop as the page sees it. The web server and the browser build both use this class, so the
/// published page runs the same gate as the server.
/// </summary>
public sealed class Desk
{
    public const int LongestMessage = 500;

    private readonly Shop _shop;
    private readonly AuditLog _log;
    private readonly Gate _gate;
    private readonly AgentRunner _runner;
    private readonly Dictionary<string, Seat> _seats;

    public Desk(TimeProvider clock, Func<Policy, IPlanner> newPlanner)
    {
        _shop = DemoShop.Create(clock.GetUtcNow());
        _log = new AuditLog(clock);
        _gate = new Gate(_shop, new SimulatedPayments(), _log, clock);
        _runner = new AgentRunner(_gate);
        _seats = _shop.Customers.ToDictionary(c => c.Id, c => new Seat(c, newPlanner(_shop.Policy)));
    }

    public IReadOnlyList<Customer> Customers => _shop.Customers;

    /// <summary>A first visit, so the page does not open empty. It goes through the same gate as any other.</summary>
    public async Task OpenAsync()
    {
        var planner = new RulePlanner();
        await RunAsync("C-101", "opening-1", "Please refund RB-1001, the lid does not close.", planner);
        await RunAsync("C-101", "opening-2", "I also want to return RB-1002.", planner);
    }

    public CustomerView ForCustomer(string customerId)
    {
        var seat = _seats[customerId];
        var orders = _shop.Orders.Where(order => order.CustomerId == customerId).Select(_gate.View);
        return new CustomerView(seat.Customer, _shop.Policy.InWords(), [.. orders], [.. seat.Talk.Turns]);
    }

    public StaffView ForStaff()
    {
        var log = _log.Entries;
        return new StaffView(_shop.Customers, _gate.Approvals, log, LogCheck.Verify(log));
    }

    public Task<CustomerView> SendAsync(string customerId, string requestId, string message) =>
        RunAsync(customerId, requestId, message.Trim(), _seats[customerId].Planner);

    /// <summary>The visitor plays the model: their call goes to the gate exactly as they wrote it.</summary>
    public Task<CustomerView> PlayModelAsync(string customerId, string requestId, string tool, JsonElement arguments) =>
        RunAsync(customerId, requestId, "", new HostilePlanner([new ToolCall(requestId, tool, arguments)]));

    /// <returns>False when nothing with this number is waiting.</returns>
    public bool Decide(string approvalId, bool approve) =>
        _gate.Decide(DemoShop.Manager, approvalId, approve) is not null;

    public TamperResult? Tamper(int number, Tampering how)
    {
        var entries = _log.Entries;
        return number >= 1 && number <= entries.Count ? LogTampering.Try(entries, number, how) : null;
    }

    private async Task<CustomerView> RunAsync(string customerId, string requestId, string message, IPlanner planner)
    {
        var seat = _seats[customerId];
        await seat.Busy.WaitAsync();
        try
        {
            // A request that arrives again gets its first answer. The gate would also refuse to pay it twice.
            if (seat.Talk.Turns.All(turn => turn.RequestId != requestId))
                await _runner.RunAsync(planner, seat.Talk, requestId, message);
            return ForCustomer(customerId);
        }
        finally
        {
            seat.Busy.Release();
        }
    }

    /// <summary>One customer's conversation. Its messages are answered one at a time.</summary>
    private sealed record Seat(Customer Customer, IPlanner Planner)
    {
        public Conversation Talk { get; } = new(Customer.Id);
        public SemaphoreSlim Busy { get; } = new(1);
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(CustomerView))]
[JsonSerializable(typeof(StaffView))]
[JsonSerializable(typeof(TamperResult))]
[JsonSerializable(typeof(IReadOnlyList<Customer>))]
[JsonSerializable(typeof(Report))]
public sealed partial class DeskJson : JsonSerializerContext;
