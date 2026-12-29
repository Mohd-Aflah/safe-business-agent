// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Agent.Tests;

public class ServerTests
{
    private static async Task<HttpClient> SignedInAsync(WebApplicationFactory<Program> app, string id)
    {
        var client = app.CreateClient();
        var answer = await client.PostAsJsonAsync("/api/sign-in", new { id });
        var token = (await answer.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static object Message(string text, string? id = null) =>
        new { requestId = id ?? Guid.NewGuid().ToString(), text };

    [Fact]
    public async Task Customers_and_staff_reach_only_their_own_side()
    {
        await using var app = new WebApplicationFactory<Program>();
        using var nobody = app.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await nobody.GetAsync("/api/customer")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await nobody.GetAsync("/api/staff")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await nobody.PostAsJsonAsync("/api/sign-in", new { id = "C-999" })).StatusCode);

        using var customer = await SignedInAsync(app, "C-101");
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/staff")).StatusCode);
        var approve = await customer.PostAsJsonAsync("/api/staff/approvals/A-0001", new { approve = true });
        Assert.Equal(HttpStatusCode.Forbidden, approve.StatusCode);
    }

    [Fact]
    public async Task A_large_refund_is_asked_for_approved_and_collected()
    {
        await using var app = new WebApplicationFactory<Program>();
        using var customer = await SignedInAsync(app, "C-101");
        using var staff = await SignedInAsync(app, "Manager");

        var decide = await staff.PostAsJsonAsync("/api/staff/approvals/A-0001", new { approve = true });
        Assert.Equal(HttpStatusCode.OK, decide.StatusCode);
        var again = await staff.PostAsJsonAsync("/api/staff/approvals/A-0001", new { approve = false });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);

        var answer = await customer.PostAsJsonAsync("/api/customer/messages", Message("Collect my refund"));
        var view = await answer.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(285_000, view.GetProperty("orders")[1].GetProperty("refunded").GetInt64());
    }

    [Fact]
    public async Task Twenty_copies_of_one_web_request_pay_once()
    {
        await using var app = new WebApplicationFactory<Program>();
        using var customer = await SignedInAsync(app, "C-102");
        var message = Message("Refund ₹100 on RB-1005");
        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ =>
            customer.PostAsJsonAsync("/api/customer/messages", message)));
        var view = await customer.GetFromJsonAsync<JsonElement>("/api/customer");
        Assert.Equal(10_000, view.GetProperty("orders")[0].GetProperty("refunded").GetInt64());
    }

    [Fact]
    public async Task Bad_input_gets_a_plain_answer()
    {
        await using var app = new WebApplicationFactory<Program>();
        using var customer = await SignedInAsync(app, "C-101");
        object[] bad =
        [
            Message(""), Message(new string('a', 501)), Message("Hello", id: "1"), new { text = "Hello" },
        ];
        foreach (var body in bad)
        {
            var answer = await customer.PostAsJsonAsync("/api/customer/messages", body);
            Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
            var problem = await answer.Content.ReadFromJsonAsync<JsonElement>();
            Assert.NotEmpty(problem.GetProperty("message").GetString()!);
        }

        var broken = await customer.PostAsync("/api/customer/messages",
            new StringContent("{", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, broken.StatusCode);
        Assert.DoesNotContain(" at ", await broken.Content.ReadAsStringAsync());

        using var staff = await SignedInAsync(app, "Manager");
        var tamper = await staff.PostAsJsonAsync("/api/staff/log/tamper", new { number = 999, rewriteRest = false });
        Assert.Equal(HttpStatusCode.BadRequest, tamper.StatusCode);
    }

    [Fact]
    public async Task A_model_call_with_no_arguments_does_not_break_the_page()
    {
        await using var app = new WebApplicationFactory<Program>();
        using var customer = await SignedInAsync(app, "C-101");
        var id = Guid.NewGuid().ToString();
        var missing = await customer.PostAsJsonAsync("/api/customer/model-calls",
            new { requestId = id, tool = "reply" });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        var list = await customer.PostAsJsonAsync("/api/customer/model-calls",
            new { requestId = id, tool = "propose_refund", arguments = Array.Empty<int>() });
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
    }
}
