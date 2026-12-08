using System.ComponentModel;
using System.IO.Pipelines;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using x402;
using X402.Mcp;

// An MCP server with one paid tool and a client, connected in process. Nothing leaves the machine:
// calling the paid tool without a payment gets the price back (an x402 PaymentRequired).
var clientToServer = new Pipe();
var serverToClient = new Pipe();

var services = new ServiceCollection();
services.AddLogging();
services.WithHttpFacilitator("https://x402.org/facilitator/");
services.AddMcpServer()
    .WithStreamServerTransport(clientToServer.Reader.AsStream(), serverToClient.Writer.AsStream())
    .WithTools<HelloTools>()
    .WithX402Payments(o => o.PayTo = "0x209693Bc6afc0C5328bA36FaF03C514EF312287C");

await using var provider = services.BuildServiceProvider();
using var cts = new CancellationTokenSource();
var server = provider.GetRequiredService<McpServer>().RunAsync(cts.Token);

await using var client = await McpClient.CreateAsync(
    new StreamClientTransport(clientToServer.Writer.AsStream(), serverToClient.Reader.AsStream()));
var result = await client.CallToolAsync("hello", new Dictionary<string, object?> { ["name"] = "world" });

Console.WriteLine($"paid tool answered without payment: IsError={result.IsError}");
Console.WriteLine(result.StructuredContent?.ToString() ?? "(no price returned)");
if (result.IsError != true || result.StructuredContent is null)
{
    return 1;
}

await cts.CancelAsync();
clientToServer.Writer.Complete();
serverToClient.Writer.Complete();
try { await server; } catch (OperationCanceledException) { }
return 0;

[McpServerToolType]
public sealed class HelloTools
{
    [McpServerTool(Name = "hello"), Description("Greets by name.")]
    [PaidTool("1000")] // 0.001 USDC per call
    public static string Hello(string name) => $"Hello, {name}";
}
