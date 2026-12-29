// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
using System.Text.Json;
using System.Text.RegularExpressions;
using Agent.Core;
using Agent.Lab;

namespace Agent.Server;

public sealed record Problem(string Message);

public sealed record SignInRequest(string? Id);

public sealed record SignInAnswer(string Token);

public sealed record MessageRequest(string? RequestId, string? Text);

public sealed record ModelCallRequest(string? RequestId, string? Tool, JsonElement Arguments);

public sealed record DecisionRequest(bool Approve);

public sealed record TamperRequest(int Number, bool RewriteRest);

public static partial class DeskApi
{
    private const string PersonKey = "person";

    public static void MapDeskApi(this WebApplication app)
    {
        var api = app.MapGroup("/api");
        api.MapGet("/customers", (Desk desk) => desk.Customers);
        api.MapPost("/sign-in", (SignInRequest request, SignIns people) =>
            people.Start(request.Id ?? "") is { } token
                ? Results.Ok(new SignInAnswer(token))
                : Results.BadRequest(new Problem("There is no such person.")));

        var customer = api.MapGroup("/customer").AddEndpointFilter(Only(Role.Customer));
        customer.MapGet("/", (HttpContext http, Desk desk) => desk.ForCustomer(PersonOf(http).Id));
        customer.MapPost("/messages", SendAsync);
        customer.MapPost("/model-calls", PlayModelAsync);

        var staff = api.MapGroup("/staff").AddEndpointFilter(Only(Role.Staff));
        staff.MapGet("/", (Desk desk) => desk.ForStaff());
        staff.MapPost("/approvals/{id}", (string id, DecisionRequest request, Desk desk) =>
            desk.Decide(id, request.Approve)
                ? Results.Ok(desk.ForStaff())
                : Results.Conflict(new Problem("This request is not waiting any more.")));
        staff.MapPost("/log/tamper", (TamperRequest request, Desk desk) =>
            desk.Tamper(request.Number, request.RewriteRest ? Tampering.RewriteRest : Tampering.AlterOne) is { } result
                ? Results.Ok(result)
                : Results.BadRequest(new Problem("There is no such entry.")));
    }

    private static async Task<IResult> SendAsync(HttpContext http, MessageRequest request, Desk desk)
    {
        if (!RequestIdShape().IsMatch(request.RequestId ?? "")) return BadRequestId();
        if (string.IsNullOrWhiteSpace(request.Text) || request.Text.Length > Desk.LongestMessage)
            return Results.BadRequest(new Problem($"Write 1 to {Desk.LongestMessage} characters."));
        return Results.Ok(await desk.SendAsync(PersonOf(http).Id, request.RequestId!, request.Text));
    }

    private static async Task<IResult> PlayModelAsync(HttpContext http, ModelCallRequest request, Desk desk)
    {
        if (!RequestIdShape().IsMatch(request.RequestId ?? "")) return BadRequestId();
        if (request.Tool is null or { Length: > 50 } || request.Arguments.ValueKind == JsonValueKind.Undefined)
            return Results.BadRequest(new Problem("Give a tool and its arguments."));
        return Results.Ok(await desk.PlayModelAsync(
            PersonOf(http).Id, request.RequestId!, request.Tool, request.Arguments));
    }

    private static Func<EndpointFilterInvocationContext, EndpointFilterDelegate, ValueTask<object?>> Only(Role role) =>
        async (context, next) =>
        {
            var http = context.HttpContext;
            if (http.RequestServices.GetRequiredService<SignIns>().Find(http.Request) is not { } person)
                return Results.Json(new Problem("Sign in first."), statusCode: StatusCodes.Status401Unauthorized);
            if (person.Role != role)
                return Results.Json(new Problem("This is not yours to open."), statusCode: StatusCodes.Status403Forbidden);
            http.Items[PersonKey] = person;
            return await next(context);
        };

    private static SignedIn PersonOf(HttpContext http) => (SignedIn)http.Items[PersonKey]!;

    private static IResult BadRequestId() => Results.BadRequest(new Problem("The request id must be a new GUID."));

    [GeneratedRegex(@"\A[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}\z")]
    private static partial Regex RequestIdShape();
}
