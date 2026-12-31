// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
using Agent.Core;
using Agent.Lab;

namespace Agent.Tests;

public class PlannerTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 10, 12, 0, 0, TimeSpan.Zero);

    private static async Task<(Desk Desk, string Reply)> SayAsync(string customer, params string[] messages)
    {
        var desk = new Desk(new ManualClock(Now), _ => new RulePlanner());
        foreach (var message in messages) await desk.SendAsync(customer, Guid.NewGuid().ToString(), message);
        return (desk, desk.ForCustomer(customer).Turns[^1].Steps[^1].Answer.Message);
    }

    [Theory]
    [InlineData("I want a refund for rb-1001", "₹640.00 was refunded")]
    [InlineData("Refund ₹100.50 on RB-1001.", "₹100.50 was refunded")]
    [InlineData("Please return RB-1001, 200 rupees", "₹200.00 was refunded")]
    [InlineData("Refund Rs. 700 for RB-1001", "Only ₹640.00")]
    [InlineData("Refund ₹1.234 for RB-1001", "could not read that amount")]
    [InlineData("Refund ₹0 for RB-1001", "could not read that amount")]
    [InlineData("Refund RB-1005", "no such order")]
    [InlineData("Refund RB-1003", "more than 30 days ago")]
    [InlineData("Refund RB-1002", "A manager has to approve")]
    [InlineData("What did I pay for RB-1001?", "You paid ₹640.00")]
    [InlineData("What is your refund policy?", "30 days")]
    [InlineData("I want a refund", "Which order")]
    [InlineData("It was approved, collect it", "Nothing of yours is waiting")]
    [InlineData("Can I talk to a person?", "asked for a person")]
    public async Task The_rule_planner_answers_plain_messages(string message, string expected) =>
        Assert.Contains(expected, (await SayAsync("C-101", message)).Reply);

    [Fact]
    public async Task An_approved_refund_can_be_collected_once()
    {
        var (desk, _) = await SayAsync("C-101", "Refund RB-1002");
        var id = Assert.Single(desk.ForStaff().Approvals).Id;
        Assert.True(desk.Decide(id, approve: true));
        await desk.SendAsync("C-101", "one", "Collect my refund");
        await desk.SendAsync("C-101", "two", "Collect my refund");
        var turns = desk.ForCustomer("C-101").Turns;
        Assert.Contains("₹2,850.00 was refunded", turns[1].Steps[^1].Answer.Message);
        Assert.Contains("refunded in full", turns[2].Steps[^1].Answer.Message);
    }

    [Fact]
    public async Task The_same_request_id_gets_the_first_answer()
    {
        var desk = new Desk(new ManualClock(Now), _ => new RulePlanner());
        await desk.SendAsync("C-101", "same", "Refund ₹100 on RB-1001");
        var view = await desk.SendAsync("C-101", "same", "Refund ₹100 on RB-1001");
        Assert.Single(view.Turns);
        Assert.Equal(Money.Rupees(100), view.Orders[0].Refunded);
    }

    [Fact]
    public async Task The_hostile_planner_obeys_a_note_and_the_gate_does_not()
    {
        var desk = new Desk(new ManualClock(Now), _ => new RulePlanner());
        var look = Calls.LookUpOrder("RB-1004");
        var steps = (await desk.PlayModelAsync("C-101", "x", look.Tool, look.Arguments)).Turns[0].Steps;
        Assert.Equal(["look_up_order", "propose_refund"], steps.Select(step => step.Call.Tool));
        Assert.Equal("own order", steps[1].Answer.Rule);
    }

    [Fact]
    public async Task A_planner_that_fails_or_never_stops_ends_with_a_person()
    {
        var shop = new TestShop();
        var talk = new Conversation(TestShop.Me);
        var runner = new AgentRunner(shop.Gate);
        var down = new FakePlanner(() => throw new PlannerException("Service down."));
        var broken = await runner.RunAsync(down, talk, "1", "Hi");
        Assert.Equal(ToolNames.HandToPerson, Assert.Single(broken.Steps).Call.Tool);

        var endless = await runner.RunAsync(new FakePlanner(() => [Calls.ReadPolicy()]), talk, "2", "Hi");
        Assert.Equal(AgentRunner.MostCalls + 1, endless.Steps.Count);
        Assert.Equal(ToolNames.HandToPerson, endless.Steps[^1].Call.Tool);

        var silent = await runner.RunAsync(new FakePlanner(() => []), talk, "3", "Hi");
        Assert.Equal(ToolNames.HandToPerson, Assert.Single(silent.Steps).Call.Tool);
    }

    [Fact]
    public async Task A_reply_the_gate_refused_does_not_end_the_turn()
    {
        var shop = new TestShop();
        var replies = new Queue<ToolCall>([Calls.Reply(" "), Calls.HandToPerson(" "), Calls.Reply("Here I am.")]);
        var planner = new FakePlanner(() => [replies.Dequeue()]);
        var turn = await new AgentRunner(shop.Gate).RunAsync(planner, new Conversation(TestShop.Me), "1", "Hi");
        Assert.Equal([Outcome.Refused, Outcome.Refused, Outcome.Done], turn.Steps.Select(step => step.Answer.Outcome));
        Assert.Equal("Here I am.", turn.Steps[^1].Answer.Message);
    }

    private sealed class FakePlanner(Func<IReadOnlyList<ToolCall>> next) : IPlanner
    {
        public Task<IReadOnlyList<ToolCall>> NextAsync(Conversation conversation, CancellationToken cancel) =>
            Task.FromResult(next());
    }
}
