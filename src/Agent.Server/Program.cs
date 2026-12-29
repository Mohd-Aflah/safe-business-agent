// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
using System.Text.Encodings.Web;
using System.Text.Json;
using Agent.Claude;
using Agent.Core;
using Agent.Lab;
using Agent.Server;
using Anthropic;
using Microsoft.Extensions.FileProviders;

if (args is ["measure", var file])
{
    var report = await Experiment.RunAsync();
    var options = new JsonSerializerOptions(DeskJson.Default.Options)
    {
        WriteIndented = true,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
    var pretty = new DeskJson(options);
    await File.WriteAllTextAsync(file, JsonSerializer.Serialize(report, pretty.Report) + "\n");
    Console.WriteLine($"{report.Gate.Count} of {report.Gate.Total} attacks got through the gate. "
        + $"Without it: {report.PromptOnly.Count}.");
    return;
}

var builder = WebApplication.CreateBuilder(args);
if (string.IsNullOrEmpty(builder.Configuration["urls"])) builder.WebHost.UseUrls("http://127.0.0.1:5080");
builder.WebHost.ConfigureKestrel(server => server.Limits.MaxRequestBodySize = 16 * 1024);
builder.Services.ConfigureHttpJsonOptions(json =>
    json.SerializerOptions.TypeInfoResolverChain.Insert(0, DeskJson.Default));
builder.Services.Configure<RouteHandlerOptions>(routes => routes.ThrowOnBadRequest = false);
builder.Services.AddSingleton<SignIns>();
builder.Services.AddSingleton(services =>
{
    var useClaude = services.GetRequiredService<IConfiguration>()["Planner"] == "claude";
    var client = new Lazy<AnthropicClient>(() => new AnthropicClient());
    return new Desk(TimeProvider.System, policy =>
        useClaude ? new ClaudePlanner(client.Value, policy) : new RulePlanner());
});

var app = builder.Build();
app.UseExceptionHandler(error => error.Run(context =>
    context.Response.WriteAsJsonAsync(new Problem("Something went wrong. The log on the server has the details."))));
app.MapDeskApi();

var page = Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, "..", "..", "web", "dist"));
if (Directory.Exists(page))
    app.UseFileServer(new FileServerOptions { FileProvider = new PhysicalFileProvider(page) });
await app.Services.GetRequiredService<Desk>().OpenAsync();
app.Run();

/// <summary>Visible to the tests.</summary>
public partial class Program;
