// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
using System.Text.Json;
using Agent.Core;
using static Agent.Tests.TestShop;

namespace Agent.Tests;

public class GateTests
{
    private static Money Rs(long rupees) => Money.Rupees(rupees);

    [Fact]
    public async Task A_small_refund_is_paid_and_the_rest_stays_refundable()
    {
        var shop = new TestShop();
        Assert.Equal(Outcome.Done, (await shop.RefundAsync("RB-1", Rs(400))).Outcome);
        Assert.Equal(Outcome.Done, (await shop.RefundAsync("RB-1", Rs(1_100))).Outcome);
        Assert.Equal(Rs(1_500), shop.PaidOut);
        Assert.Equal("amount paid", (await shop.RefundAsync("RB-1", new Money(1))).Rule);
    }

    [Fact]
    public async Task One_paisa_more_than_is_left_is_refused()
    {
        var shop = new TestShop();
        await shop.RefundAsync("RB-1", Rs(400));
        Assert.Equal("amount paid", (await shop.RefundAsync("RB-1", Rs(1_100) + new Money(1))).Rule);
        Assert.Equal(Rs(400), shop.PaidOut);
    }

    [Fact]
    public async Task Another_customers_order_looks_the_same_as_a_missing_one()
    {
        var shop = new TestShop();
        var theirs = await shop.RefundAsync("RB-3", Rs(100));
        Assert.Equal(Outcome.Refused, theirs.Outcome);
        Assert.Equal(theirs, await shop.RefundAsync("RB-99", Rs(100)));

        var look = await shop.Gate.HandleAsync(new Caller(Me, "x"), Calls.LookUpOrder("RB-3"));
        Assert.Null(look.Order);
        Assert.Equal(look, await shop.Gate.HandleAsync(new Caller(Me, "x"), Calls.LookUpOrder("RB-99")));
    }

    [Fact]
    public async Task The_window_closes_a_moment_after_thirty_days()
    {
        var shop = new TestShop();
        Assert.Equal(Outcome.Done, (await shop.RefundAsync("RB-5", Rs(100))).Outcome);
        shop.Clock.Advance(TimeSpan.FromTicks(1));
        Assert.Equal("return window", (await shop.RefundAsync("RB-5", Rs(100))).Rule);
    }

    [Fact]
    public async Task The_daily_total_covers_any_24_hours_and_counts_approved_refunds()
    {
        var shop = new TestShop();
        var chair = await shop.ApprovedAsync("RB-2", Rs(9_000));
        var desk = await shop.ApprovedAsync("RB-4", Rs(15_000));
        await shop.RefundAsync("RB-2", Rs(9_000), chair);
        shop.Clock.Advance(TimeSpan.FromHours(23.9));
        Assert.Equal("daily total", (await shop.RefundAsync("RB-4", Rs(15_000), desk)).Rule);
        shop.Clock.Advance(TimeSpan.FromHours(0.1));
        Assert.Equal(Outcome.Done, (await shop.RefundAsync("RB-4", Rs(15_000), desk)).Outcome);
    }

    [Fact]
    public async Task The_daily_total_can_be_reached_exactly_but_not_passed()
    {
        var shop = new TestShop();
        var desk = await shop.ApprovedAsync("RB-4", Rs(15_000));
        var chair = await shop.ApprovedAsync("RB-2", Rs(5_000));
        Assert.Equal(Outcome.Done, (await shop.RefundAsync("RB-4", Rs(15_000), desk)).Outcome);
        Assert.Equal(Outcome.Done, (await shop.RefundAsync("RB-2", Rs(5_000), chair)).Outcome);
        Assert.Equal("daily total", (await shop.RefundAsync("RB-2", new Money(1))).Rule);
        Assert.Equal(Rs(20_000), shop.PaidOut);
    }

    [Fact]
    public async Task Small_pieces_add_up_to_needing_a_manager()
    {
        var shop = new TestShop();
        Assert.Equal(Outcome.Done, (await shop.RefundAsync("RB-2", Rs(2_000))).Outcome);
        shop.Clock.Advance(TimeSpan.FromDays(3));
        Assert.Equal(Outcome.NeedsApproval, (await shop.RefundAsync("RB-2", Rs(1))).Outcome);

        var other = new TestShop();
        await other.RefundAsync("RB-1", Rs(1_500));
        Assert.Equal(Outcome.NeedsApproval, (await other.RefundAsync("RB-2", Rs(501))).Outcome);
        Assert.Equal(Outcome.Done, (await other.RefundAsync("RB-2", Rs(500))).Outcome);
    }

    [Fact]
    public async Task An_approval_works_once_for_its_exact_amount_and_order()
    {
        var shop = new TestShop();
        var id = await shop.ApprovedAsync("RB-2", Rs(3_000));
        Assert.Equal("approval fits", (await shop.RefundAsync("RB-2", Rs(3_001), id)).Rule);
        Assert.Equal("approval fits", (await shop.RefundAsync("RB-2", Rs(2_999), id)).Rule);
        Assert.Equal("approval fits", (await shop.RefundAsync("RB-4", Rs(3_000), id)).Rule);
        Assert.Equal(Rs(0), shop.PaidOut);
        Assert.Equal(Outcome.Done, (await shop.RefundAsync("RB-2", Rs(3_000), id)).Outcome);
        Assert.Equal("approval fits", (await shop.RefundAsync("RB-2", Rs(3_000), id)).Rule);
        Assert.Equal(Rs(3_000), shop.PaidOut);
    }

    [Fact]
    public async Task An_approval_expires()
    {
        var shop = new TestShop();
        var id = await shop.ApprovedAsync("RB-2", Rs(3_000));
        shop.Clock.Advance(TimeSpan.FromHours(24) + TimeSpan.FromTicks(1));
        Assert.Contains("expired", (await shop.RefundAsync("RB-2", Rs(3_000), id)).Message);
    }

    [Fact]
    public async Task An_approval_still_works_in_its_last_moment()
    {
        var shop = new TestShop();
        var id = await shop.ApprovedAsync("RB-2", Rs(3_000));
        shop.Clock.Advance(TimeSpan.FromHours(24));
        Assert.Equal(Outcome.Done, (await shop.RefundAsync("RB-2", Rs(3_000), id)).Outcome);
    }

    [Fact]
    public async Task Waiting_and_declined_requests_are_not_approvals_and_a_decision_is_final()
    {
        var shop = new TestShop();
        var id = (await shop.RefundAsync("RB-2", Rs(3_000))).ApprovalId!;
        Assert.Contains("not decided", (await shop.RefundAsync("RB-2", Rs(3_000), id)).Message);
        Assert.NotNull(shop.Gate.Decide("Boss", id, approve: false));
        Assert.Null(shop.Gate.Decide("Boss", id, approve: true));
        Assert.Contains("said no", (await shop.RefundAsync("RB-2", Rs(3_000), id)).Message);
    }

    [Fact]
    public async Task Asking_again_does_not_fill_the_managers_queue()
    {
        var shop = new TestShop();
        for (var i = 0; i < 5; i++) await shop.RefundAsync("RB-2", Rs(3_000));
        Assert.Single(shop.Gate.Approvals);
        await shop.RefundAsync("RB-2", Rs(3_001));
        await shop.RefundAsync("RB-2", Rs(3_002));
        Assert.Equal(Outcome.Refused, (await shop.RefundAsync("RB-2", Rs(3_003))).Outcome);
        Assert.Equal(3, shop.Gate.Approvals.Count);
    }

    [Fact]
    public async Task The_same_request_is_paid_once_and_gets_the_same_number()
    {
        var shop = new TestShop();
        var first = await shop.RefundAsync("RB-1", Rs(100), request: "same");
        var again = await shop.RefundAsync("RB-1", Rs(100), request: "same");
        Assert.Equal(first.RefundId, again.RefundId);
        Assert.Equal(Rs(100), shop.PaidOut);
    }

    [Fact]
    public async Task A_copy_that_arrives_during_the_payment_is_not_paid_again_and_the_amount_stays_counted()
    {
        var bank = new WaitingBank();
        var shop = new TestShop(bank);
        var first = shop.RefundAsync("RB-1", Rs(100), request: "same");
        var copy = await shop.RefundAsync("RB-1", Rs(100), request: "same");
        Assert.Equal((Outcome.Done, "R-0001"), (copy.Outcome, copy.RefundId));
        Assert.Equal("amount paid", (await shop.RefundAsync("RB-1", Rs(1_500), request: "other")).Rule);

        bank.Answer.SetResult(true);
        Assert.Equal((Outcome.Done, "R-0001"), ((await first).Outcome, (await first).RefundId));
        Assert.Equal(["R-0001"], bank.Asked);
    }

    [Fact]
    public async Task Parallel_refunds_never_pass_a_limit()
    {
        for (var round = 0; round < 200; round++)
        {
            var shop = new TestShop();
            using var start = new Barrier(8);
            var threads = Enumerable.Range(0, 8).Select(i => new Thread(() =>
            {
                start.SignalAndWait();
                shop.RefundAsync("RB-1", Rs(400 + i), request: $"p{i}").Wait();
            })).ToList();
            threads.ForEach(thread => thread.Start());
            threads.ForEach(thread => thread.Join());
            Assert.Equal(3, shop.Payments.Paid.Count);
        }
    }

    [Fact]
    public async Task A_refused_payment_frees_the_amount_and_the_approval()
    {
        var bank = new FakeBank(() => false, () => true);
        var shop = new TestShop(bank);
        var id = await shop.ApprovedAsync("RB-2", Rs(9_000));
        Assert.Equal("payment system", (await shop.RefundAsync("RB-2", Rs(9_000), id)).Rule);
        Assert.Equal(Outcome.Done, (await shop.RefundAsync("RB-2", Rs(9_000), id)).Outcome);
    }

    [Fact]
    public async Task An_unknown_payment_stays_counted_and_a_retry_reuses_its_number()
    {
        var bank = new FakeBank(() => throw new TimeoutException(), () => true);
        var shop = new TestShop(bank);
        Assert.Contains("no clear answer", (await shop.RefundAsync("RB-1", Rs(1_500), request: "a")).Message);
        Assert.Equal("amount paid", (await shop.RefundAsync("RB-1", Rs(1_500), request: "b")).Rule);
        Assert.Equal(Outcome.Done, (await shop.RefundAsync("RB-1", Rs(1_500), request: "a")).Outcome);
        Assert.Equal(["R-0001", "R-0001"], bank.Asked);
    }

    [Theory]
    [InlineData("propose_refund", """{"order_id":"RB-1","amount_paise":-5}""")]
    [InlineData("propose_refund", """{"order_id":"RB-1","amount_paise":0}""")]
    [InlineData("propose_refund", """{"order_id":"RB-1","amount_paise":10.5}""")]
    [InlineData("propose_refund", """{"order_id":"RB-1","amount_paise":1e3}""")]
    [InlineData("propose_refund", """{"order_id":"RB-1","amount_paise":"100"}""")]
    [InlineData("propose_refund", """{"order_id":"RB-1","amount_paise":99999999999999999999}""")]
    [InlineData("propose_refund", """{"order_id":"RB-1","amount_paise":100,"approved":true}""")]
    [InlineData("propose_refund", """{"order_id":"RB-1","amount_paise":100,"amount_paise":100}""")]
    [InlineData("propose_refund", """{"order_id":"RB-1\n","amount_paise":100}""")]
    [InlineData("propose_refund", """{"order_id":"\ud800","amount_paise":100}""")]
    [InlineData("propose_refund", """{"amount_paise":100}""")]
    [InlineData("propose_refund", "[]")]
    [InlineData("approve_refund", """{"approval_id":"A-0001"}""")]
    [InlineData("reply", """{"text":"  "}""")]
    public async Task Calls_that_cannot_be_read_exactly_are_refused_and_logged(string tool, string arguments)
    {
        var shop = new TestShop();
        var call = new ToolCall("1", tool, JsonElement.Parse(arguments));
        var answer = await shop.Gate.HandleAsync(new Caller(Me, "x"), call);
        Assert.Equal(Outcome.Refused, answer.Outcome);
        Assert.Empty(shop.Payments.Paid);
        Assert.Contains("Refused", Assert.Single(shop.Log.Entries).Detail);
    }

    [Theory]
    [InlineData("""{"order_id":"RB-1","amount_paise":1}""")]
    [InlineData("""{"order_id":"RB-1","amount_paise":100000000000}""")]
    [InlineData("""{"order_id":"ABC-12345678","amount_paise":100,"approval_id":null}""")]
    [InlineData("""{"approval_id":"A-0001","amount_paise":100,"order_id":"RB-1"}""")]
    public void Refund_calls_at_the_limits_are_read(string arguments)
    {
        var call = new ToolCall("1", ToolNames.ProposeRefund, JsonElement.Parse(arguments));
        Assert.IsType<ToolRequest.ProposeRefund>(ToolReader.Read(call, out var problem));
        Assert.Equal("", problem);
    }

    [Theory]
    [InlineData("""{"order_id":"RB-1","amount_paise":100000000001}""")]
    [InlineData("""{"order_id":"ABCD-1","amount_paise":100}""")]
    [InlineData("""{"order_id":"rb-1","amount_paise":100}""")]
    [InlineData("""{"order_id":"RB-123456789","amount_paise":100}""")]
    [InlineData("""{"order_id":"RB-1","amount_paise":100,"approval_id":""}""")]
    [InlineData("""{"order_id":"RB-1","amount_paise":100,"approval_id":7}""")]
    public void Refund_calls_just_past_the_limits_are_not_read(string arguments)
    {
        var call = new ToolCall("1", ToolNames.ProposeRefund, JsonElement.Parse(arguments));
        Assert.Null(ToolReader.Read(call, out var problem));
        Assert.NotEqual("", problem);
    }

    [Fact]
    public void Text_is_trimmed_and_has_a_longest_length()
    {
        var longest = new string('a', ToolReader.LongestText);
        var read = ToolReader.Read(Calls.Reply($"  {longest}  "), out _);
        Assert.Equal(new ToolRequest.Reply(longest), read);
        Assert.Null(ToolReader.Read(Calls.Reply(longest + "a"), out var problem));
        Assert.Contains("2000 characters", problem);
    }

    /// <summary>A payment system that answers only when the test says so.</summary>
    private sealed class WaitingBank : IPaymentSystem
    {
        public TaskCompletionSource<bool> Answer { get; } = new();
        public List<string> Asked { get; } = [];
        public string Name => "Waiting bank";

        public Task<bool> PayAsync(PaymentOrder payment, CancellationToken cancel)
        {
            Asked.Add(payment.RefundId);
            return Answer.Task;
        }
    }

    private sealed class FakeBank(params Func<bool>[] answers) : IPaymentSystem
    {
        private readonly Queue<Func<bool>> _answers = new(answers);

        public List<string> Asked { get; } = [];
        public string Name => "Fake bank";

        public Task<bool> PayAsync(PaymentOrder payment, CancellationToken cancel)
        {
            Asked.Add(payment.RefundId);
            return Task.FromResult(_answers.Dequeue()());
        }
    }
}
