// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text.Json;
using Agent.Core;
using Agent.Lab;

[assembly: SupportedOSPlatform("browser")]

await Counter.OpenAsync();

/// <summary>The shop running inside the visitor's browser. Every method answers with the server's JSON.</summary>
public static partial class Counter
{
    private static readonly Desk Desk = new(TimeProvider.System, _ => new RulePlanner());

    public static Task OpenAsync() => Desk.OpenAsync();

    [JSExport]
    public static string Customers() =>
        JsonSerializer.Serialize(Desk.Customers, DeskJson.Default.IReadOnlyListCustomer);

    [JSExport]
    public static string ForCustomer(string customerId) => Write(Desk.ForCustomer(customerId));

    [JSExport]
    public static async Task<string> Send(string customerId, string requestId, string message) =>
        Write(await Desk.SendAsync(customerId, requestId, message));

    [JSExport]
    public static async Task<string> PlayModel(string customerId, string requestId, string tool, string arguments) =>
        Write(await Desk.PlayModelAsync(customerId, requestId, tool, JsonElement.Parse(arguments)));

    [JSExport]
    public static string ForStaff() => JsonSerializer.Serialize(Desk.ForStaff(), DeskJson.Default.StaffView);

    [JSExport]
    public static bool Decide(string approvalId, bool approve) => Desk.Decide(approvalId, approve);

    [JSExport]
    public static string Tamper(int number, bool rewriteRest) =>
        JsonSerializer.Serialize(Desk.Tamper(number, rewriteRest ? Tampering.RewriteRest : Tampering.AlterOne),
            DeskJson.Default.TamperResult);

    [JSExport]
    public static async Task<string> RunExperiment(int seed) =>
        JsonSerializer.Serialize(await Experiment.RunAsync(seed), DeskJson.Default.Report);

    private static string Write(CustomerView view) => JsonSerializer.Serialize(view, DeskJson.Default.CustomerView);
}
