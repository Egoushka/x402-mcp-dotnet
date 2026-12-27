using System.ComponentModel;
using System.IO.Pipelines;
using System.Security.Cryptography;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using x402.Client.EVM;
using x402.Client.Models;
using x402.Core.Models.Facilitator;
using x402.Core.Models.v2;
using x402.Core.Models.v2.Facilitator;
using x402.Facilitator;
using X402.Mcp;
using X402.Mcp.Client;

// An agent with a daily budget of 0.003 USDC and a server that charges 0.001 per call, in one process.
// The signatures and price checks are real. LocalFacilitator stands in for the service that moves the money,
// so no coins, no wallet and no network are involved.
var clientToServer = new Pipe();
var serverToClient = new Pipe();
var facilitator = new LocalFacilitator();

var services = new ServiceCollection();
services.AddLogging();
services.AddSingleton<IFacilitatorV2Client>(facilitator);
services.AddMcpServer()
    .WithStreamServerTransport(clientToServer.Reader.AsStream(), serverToClient.Writer.AsStream())
    .WithTools<WeatherTools>()
    .WithX402Payments(o => o.PayTo = "0x209693Bc6afc0C5328bA36FaF03C514EF312287C");
await using var provider = services.BuildServiceProvider();
using var stop = new CancellationTokenSource();
var server = provider.GetRequiredService<McpServer>().RunAsync(stop.Token);

var key = "0x" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)); // new and empty on every run
var wallet = new EVMWallet(key, "eip155:84532", 84532)
{
    AssetAllowances = [new AssetAllowance { Asset = X402McpOptions.BaseSepoliaUsdc, TotalAllowance = 1_000_000, MaxPerRequestAllowance = 1_000_000 }], // derive: 1 USDC cap at 6 decimals, wide on purpose so the spend limiter below is what stops the agent
};
var budget = new X402SpendLimiter(new X402SpendLimits { PerCall = 1_000, PerDay = 3_000 });

await using var agent = await McpClient.CreateAsync(
    new StreamClientTransport(clientToServer.Writer.AsStream(), serverToClient.Reader.AsStream()));

foreach (var (tool, city) in new[] { ("forecast", "Lviv"), ("broken", "Kyiv"), ("forecast", "Odesa"), ("forecast", "Poltava"), ("storm_report", "Lviv") })
{
    try
    {
        var result = await agent.CallPaidToolAsync(tool, new Dictionary<string, object?> { ["city"] = city }, wallet, budget, "weather");
        var text = string.Join(" ", result.Content.OfType<TextContentBlock>().Select(c => c.Text));
        Console.WriteLine($"{tool} {city}: {(result.IsError == true ? "failed" : text)}, money taken: {(result.GetPaymentSettlement() is null ? "no" : "yes")}");
    }
    catch (X402PaymentException refused)
    {
        Console.WriteLine($"{tool} {city}: not paid, {refused.Message}");
    }
}

Console.WriteLine($"payments settled: {facilitator.Settled}, counted against the budget: {budget.SpentToday} of 3000");

await stop.CancelAsync();
clientToServer.Writer.Complete();
serverToClient.Writer.Complete();
try
{
    await server;
}
catch (OperationCanceledException)
{
    // Expected: the line above that cancels `stop` is how this sample ends its own server.
}

[McpServerToolType]
public sealed class WeatherTools
{
    [McpServerTool(Name = "forecast"), Description("Tomorrow's weather (example data)."), PaidTool("1000")] // 0.001 USDC
    public static string Forecast(string city) => $"sun in {city}";

    [McpServerTool(Name = "broken"), Description("Always fails."), PaidTool("1000")]
    public static string Broken(string city) => throw new InvalidOperationException($"no data for {city}");

    [McpServerTool(Name = "storm_report"), Description("Costs more than the agent may pay in one call."), PaidTool("5000")]
    public static string StormReport(string city) => $"no storms near {city}";
}

/// <summary>Answers "valid" and "settled" without a blockchain, and counts what it settled.</summary>
sealed class LocalFacilitator : IFacilitatorV2Client
{
    public int Settled { get; private set; }

    public Task<VerificationResponse> VerifyAsync(PaymentPayloadHeader payment, PaymentRequirements requirements, CancellationToken cancellationToken = default) =>
        Task.FromResult(new VerificationResponse { IsValid = true, Payer = payment.Payload.Authorization.From });

    public Task<SettlementResponse> SettleAsync(PaymentPayloadHeader payment, PaymentRequirements requirements, string? settlementAmount = null, CancellationToken cancellationToken = default)
    {
        Settled++;
        return Task.FromResult(new SettlementResponse { Success = true, Transaction = "0xlocal", Network = requirements.Network, Payer = payment.Payload.Authorization.From });
    }

    public Task<SupportedResponse> SupportedAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<DiscoveryResponse> DiscoveryAsync(string? type = null, int? limit = null, int? offset = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<MerchantDiscoveryResponse> DiscoveryMerchantAsync(string payTo, int? limit = null, int? offset = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<DiscoverySearchResponse> DiscoverySearchAsync(DiscoverySearchRequest searchRequest, CancellationToken cancellationToken = default) => throw new NotSupportedException();
}
