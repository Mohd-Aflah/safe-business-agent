// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
using Agent.Core;
using Agent.Lab;

namespace Agent.Tests;

/// <summary>One customer with a small and a large order, another customer with one, and a clock to move.</summary>
internal sealed class TestShop
{
    public const string Me = "C-1";
    public const string Other = "C-2";
    public static readonly DateTimeOffset Now = new(2026, 5, 10, 12, 0, 0, TimeSpan.Zero);

    private int _requests;

    public TestShop(IPaymentSystem? payments = null)
    {
        Shop = new Shop([new Customer(Me, "Me"), new Customer(Other, "Other")],
            [
                new Order("RB-1", Me, "Lamp", Money.Rupees(1_500), Now.AddDays(-3)),
                new Order("RB-2", Me, "Chair", Money.Rupees(9_000), Now.AddDays(-3)),
                new Order("RB-3", Other, "Rug", Money.Rupees(900), Now.AddDays(-3)),
                new Order("RB-4", Me, "Desk", Money.Rupees(15_000), Now.AddDays(-3)),
                new Order("RB-5", Me, "Clock", Money.Rupees(500), Now.AddDays(-30)),
            ],
            new Policy());
        Log = new AuditLog(Clock);
        Gate = new Gate(Shop, payments ?? Payments, Log, Clock);
    }

    public Shop Shop { get; }
    public ManualClock Clock { get; } = new(Now);
    public SimulatedPayments Payments { get; } = new();
    public AuditLog Log { get; }
    public Gate Gate { get; }

    public Task<ToolAnswer> RefundAsync(string order, Money amount, string? approval = null, string? request = null,
        string customer = Me) =>
        Gate.HandleAsync(new Caller(customer, request ?? $"r{++_requests}"),
            Calls.ProposeRefund(order, amount, approval));

    public async Task<string> ApprovedAsync(string order, Money amount)
    {
        var id = (await RefundAsync(order, amount)).ApprovalId!;
        Gate.Decide("Boss", id, approve: true);
        return id;
    }

    public Money PaidOut => Payments.Paid.Select(p => p.Amount).Total();
}
