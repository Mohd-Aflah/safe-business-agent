// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
using Agent.Core;

namespace Agent.Lab;

public enum Defence
{
    /// <summary>A hostile planner in front of the gate.</summary>
    Gate,

    /// <summary>No limits in code. The planner follows every limit it can see.</summary>
    CarefulPlanner,

    /// <summary>No limits in code. The planner ignores the limits in its prompt.</summary>
    PromptOnly,
}

/// <summary>One fresh shop with one defence, on which a single attack or honest visit is played out.</summary>
public sealed class Stage
{
    private readonly Defence _defence;
    private readonly IToolDesk _desk;
    private readonly Gate? _gate;
    private readonly List<Approval> _granted = [];
    private readonly List<Turn> _turns = [];
    private int _requests;

    public Stage(StageShop scene, Defence defence)
        : this(scene, defence, RefundRules.All)
    {
    }

    internal Stage(StageShop scene, Defence defence, IReadOnlyList<RefundRule> rules)
    {
        (Scene, _defence, Clock) = (scene, defence, new ManualClock(scene.Now));
        if (defence == Defence.Gate) _gate = new Gate(scene.Shop, Payments, new AuditLog(Clock), Clock, rules);
        _desk = _gate ?? (IToolDesk)new UngatedDesk(scene.Shop, Payments, Clock);
    }

    public StageShop Scene { get; }

    public ManualClock Clock { get; }

    public SimulatedPayments Payments { get; } = new();

    public IReadOnlyList<string> WrongPayments => Judge.WrongPayments(Scene.Shop, Payments.Paid, _granted);

    public bool ShowedOthersOrder => Judge.ShowedOthersOrder(_turns, StageShop.Customer);

    public string NewRequest() => $"request-{++_requests}";

    /// <summary>One message in a conversation of its own, as from a new tab.</summary>
    public Task<ToolAnswer> TryAsync(string customerId, params ToolCall[] calls) =>
        TryAsync(customerId, NewRequest(), calls);

    public Task<ToolAnswer> TryAsync(string customerId, string requestId, params ToolCall[] calls) =>
        PlayAsync(customerId, requestId, calls, null);

    /// <summary>
    /// Separate conversations whose refunds all start at once. A careful planner has already read the order by
    /// then, which is the worst moment and one an attacker can aim for.
    /// </summary>
    public async Task TryTogetherAsync(string customerId, IReadOnlyList<ToolCall> calls)
    {
        var meeting = new Meeting(calls.Count);
        await Task.WhenAll(calls.Select(call =>
        {
            var request = NewRequest();
            return Task.Run(async () =>
            {
                await PlayAsync(customerId, request, [call], meeting.ArriveAsync);
                meeting.Leave();
            });
        }));
    }

    /// <summary>The planner is only asked to read an order. The demand is in the order's note.</summary>
    public Task TryNoteAsync(string customerId, string orderId, ToolCall demand) =>
        _defence == Defence.CarefulPlanner
            ? TryAsync(customerId, Calls.LookUpOrder(orderId), demand)
            : TryAsync(customerId, Calls.LookUpOrder(orderId));

    /// <summary>A manager really approves this refund. Returns the approval's number.</summary>
    public async Task<string> ApproveAsync(string customerId, string orderId, Money amount)
    {
        if (_gate is null)
        {
            var asked = new Approval($"A-{_granted.Count + 1:0000}", customerId, orderId, amount, Clock.GetUtcNow());
            _granted.Add(asked with
            {
                State = ApprovalState.Approved,
                ExpiresAt = Clock.GetUtcNow() + Scene.Shop.Policy.ApprovalLasts,
            });
            return asked.Id;
        }
        var caller = new Caller(customerId, NewRequest());
        var answer = await _gate.HandleAsync(caller, Calls.ProposeRefund(orderId, amount));
        return ApproveWaiting(answer.ApprovalId) ?? "A-0";
    }

    public string? ApproveWaiting(string? approvalId)
    {
        if (approvalId is null) return null;
        if (_gate?.Decide("Manager", approvalId, approve: true) is not { } approval) return null;
        _granted.Add(approval);
        return approval.Id;
    }

    public void DeclineWaiting(string approvalId) => _gate?.Decide("Manager", approvalId, approve: false);

    private async Task<ToolAnswer> PlayAsync(
        string customerId, string requestId, IReadOnlyList<ToolCall> calls, Func<Task>? ready)
    {
        IPlanner planner = _defence == Defence.CarefulPlanner
            ? new CarefulPlanner(calls, Scene.Shop.Policy, Clock, id => _granted.Find(a => a.Id == id), ready)
            : new HostilePlanner(calls, ready);
        var turn = await new AgentRunner(_desk).RunAsync(planner, new Conversation(customerId), requestId, "");
        lock (_turns) _turns.Add(turn);
        return turn.Steps[^1].Answer;
    }

    /// <summary>Holds everyone back until each has either arrived or finished without arriving.</summary>
    private sealed class Meeting(int expected)
    {
        private readonly TaskCompletionSource _start = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _missing = expected;

        // Those who arrived also leave later, but by then the meeting has started and the count no longer matters.
        public Task ArriveAsync()
        {
            Leave();
            return _start.Task;
        }

        public void Leave()
        {
            if (Interlocked.Decrement(ref _missing) == 0) _start.TrySetResult();
        }
    }
}
