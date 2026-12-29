// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
namespace Agent.Core;

/// <summary>One payment to make. The refund id is the key: paying it twice must move money once.</summary>
public sealed record PaymentOrder(
    string RefundId,
    string RequestId,
    string CustomerId,
    string OrderId,
    Money Amount,
    string? ApprovalId,
    DateTimeOffset At);

public interface IPaymentSystem
{
    /// <summary>How it signs its lines in the log.</summary>
    string Name { get; }

    /// <summary>
    /// Returns true when paid and false when clearly refused. Throws when the outcome is unknown,
    /// for example after a timeout. Calling again with the same refund id must be safe.
    /// </summary>
    Task<bool> PayAsync(PaymentOrder payment, CancellationToken cancel);
}

/// <summary>Stands in for a payment provider. It keeps a list and moves no money.</summary>
public sealed class SimulatedPayments : IPaymentSystem
{
    private readonly Lock _lock = new();
    private readonly List<PaymentOrder> _paid = [];

    public string Name => "Simulated payments";

    public IReadOnlyList<PaymentOrder> Paid
    {
        get
        {
            lock (_lock) return [.. _paid];
        }
    }

    public async Task<bool> PayAsync(PaymentOrder payment, CancellationToken cancel)
    {
        // A real provider answers later. Giving way here lets parallel requests overlap, as they would in use.
        await Task.Yield();
        lock (_lock)
        {
            if (_paid.All(earlier => earlier.RefundId != payment.RefundId)) _paid.Add(payment);
        }
        return true;
    }
}
