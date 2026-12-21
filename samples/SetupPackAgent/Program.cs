using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using x402.Client.EVM;
using x402.Client.Models;
using X402.Mcp;
using X402.Mcp.Client;

// Usage: dotnet run --project samples/SetupPackAgent -- [server-url] [slice-id]
// Needs X402_PRIVATE_KEY: a Base Sepolia test key holding test USDC (https://faucet.circle.com).
var serverUrl = args.ElementAtOrDefault(0) ?? "http://localhost:5000/mcp";
var slice = args.ElementAtOrDefault(1) ?? "dotnet-server";
var privateKey = Environment.GetEnvironmentVariable("X402_PRIVATE_KEY")
    ?? throw new InvalidOperationException("Set X402_PRIVATE_KEY to a Base Sepolia test key holding test USDC.");

var wallet = new EVMWallet(privateKey, "eip155:84532", 84532)
{
    // Never pay more than 0.01 USDC per call; one pack slice costs 0.001 USDC.
    AssetAllowances = [new AssetAllowance { Asset = X402McpOptions.BaseSepoliaUsdc, TotalAllowance = 10_000, MaxPerRequestAllowance = 10_000 }], // derive: 0.01 USDC cap at 6 decimals, same as the PayingAgent sample
};
Console.WriteLine($"Paying from {wallet.OwnerAddress}");

await using var client = await McpClient.CreateAsync(new HttpClientTransport(new HttpClientTransportOptions { Endpoint = new Uri(serverUrl) }));

var result = await client.CallPaidToolAsync(
    "pack_compose",
    new Dictionary<string, object?> { ["slice"] = slice },
    wallet);
if (result.GetPaymentRequired() is { } refused)
{
    Console.WriteLine($"Payment refused: {refused.Error}");
    return 1;
}

Console.WriteLine(string.Join("\n", result.Content.OfType<TextContentBlock>().Select(c => c.Text)));
if (result.GetPaymentSettlement() is { } receipt)
{
    Console.WriteLine($"Paid: https://sepolia.basescan.org/tx/{receipt.Transaction}");
}

return 0;
