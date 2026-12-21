# x402 MCP setup pack

Version: 2026-12-21
Canonical: https://github.com/Egoushka/x402-mcp-dotnet/blob/main/packs/x402-mcp-setup.md

Free, MIT-licensed setup notes for a .NET MCP server that charges per call with x402 on Base Sepolia. The code snippets are original and mirror this repository's README and reference docs.

## dotnet-server - Mark a .NET MCP tool as paid
Summary: Add the x402 packages, register the facilitator and `WithX402Payments`, and mark one tool with `[PaidTool("1000")]`.
Sources:
- https://github.com/Egoushka/x402-mcp-dotnet/blob/main/docs/reference/server.md
- https://github.com/Egoushka/x402-mcp-dotnet/blob/main/src/X402.Mcp/Server/X402McpServerBuilderExtensions.cs
- https://github.com/coinbase/x402/blob/main/specs/transports-v2/mcp.md

### Body

Use the .NET SDK pinned in `global.json` (`10.0.405`, roll-forward `latestFeature`) and target `net10.0`. Until `Egoushka.X402.Mcp` 0.1.0 is published to NuGet, add a project reference to `src/X402.Mcp/X402.Mcp.csproj`.

```csharp
using x402;
using X402.Mcp;

builder.Services.WithHttpFacilitator("https://x402.org/facilitator/"); // keep the trailing slash
builder.Services.AddMcpServer()
    .WithHttpTransport()
    .WithTools<RateTools>()
    .WithX402Payments(o => o.PayTo = "0xYourReceivingAddress");

[McpServerToolType]
public sealed class RateTools
{
    [McpServerTool(Name = "nbu_rate"), Description("Official NBU exchange rate to UAH.")]
    [PaidTool("1000")] // 1000 atomic units = 0.001 USDC
    public static Task<string> NbuRate(string currency) => ...;
}
```

Tools without `[PaidTool]` stay free. Defaults are USDC on Base Sepolia (`eip155:84532`, asset `0x036CbD53842c5426634e7929541eC2318f3dCF7e`). Use an explicit `Asset`/`Network`/`PayTo` on `[PaidTool]` only when that tool needs to override `X402McpOptions`.

## agent-payment - Call a paid MCP tool from a .NET agent
Summary: Use `CallPaidToolAsync` with an `EVMWallet` and an optional `X402SpendLimiter`; read the settlement receipt from the result.
Sources:
- https://github.com/Egoushka/x402-mcp-dotnet/blob/main/docs/reference/client.md
- https://github.com/Egoushka/x402-mcp-dotnet/blob/main/samples/PayingAgent/Program.cs
- https://github.com/Egoushka/x402-mcp-dotnet/blob/main/src/X402.Mcp/Client/X402McpClientExtensions.cs

### Body

```csharp
using ModelContextProtocol.Client;
using x402.Client.EVM;
using x402.Client.Models;
using X402.Mcp;
using X402.Mcp.Client;

var wallet = new EVMWallet(privateKey, "eip155:84532", 84532)
{
    AssetAllowances =
    [
        new AssetAllowance
        {
            Asset = X402McpOptions.BaseSepoliaUsdc,
            TotalAllowance = 10_000,
            MaxPerRequestAllowance = 10_000,
        },
    ],
};

await using var client = await McpClient.CreateAsync(
    new HttpClientTransport(new HttpClientTransportOptions { Endpoint = new Uri("http://localhost:5000/mcp") }));

var result = await client.CallPaidToolAsync(
    "pack_compose",
    new Dictionary<string, object?> { ["slice"] = "dotnet-server" },
    wallet);

var receipt = result.GetPaymentSettlement(); // Transaction, Payer, Network
```

Use the overload that takes an `X402SpendLimiter` and a server key from your own configuration to cap per-call, per-day and per-server spend before signing. Spend caps live in memory, count signed payments rather than settled ones, and reset when the process restarts. Never take the server key or price from server output.

## facilitator-testnet - Test a paid tool on Base Sepolia
Summary: Run the in-process suite with a fake facilitator, then run the setup pack server and paying agent against the x402.org testnet facilitator with a funded Base Sepolia key.
Sources:
- https://github.com/Egoushka/x402-mcp-dotnet/blob/main/docs/how-to/run-the-samples.md
- https://github.com/Egoushka/x402-mcp-dotnet/blob/main/samples/SetupPackServer/Program.cs
- https://github.com/Egoushka/x402-mcp-dotnet/blob/main/samples/SetupPackAgent/Program.cs
- https://x402.org/

### Body

```bash
dotnet test
# Uses a real MCP client/server and wallet in process with a fake facilitator.
# No wallet funds or network are needed.

X402__PayTo=0xYourReceivingAddress dotnet run --project samples/SetupPackServer
# Optional: X402__FacilitatorUrl, X402__PackPath, X402__ReceiptsPath.

X402_PRIVATE_KEY=0xYourTestKey dotnet run --project samples/SetupPackAgent -- http://localhost:5000/mcp dotnet-server
# In another shell. The key needs Base Sepolia test USDC from https://faucet.circle.com;
# never commit it or paste it into an issue.
```

The sample server exposes free `pack_list` and `pack_search` tools and a paid `pack_compose` tool at `/mcp`, pinned to Base Sepolia USDC. The setup pack agent calls `pack_compose` with `slice=dotnet-server` and prints the paid slice plus a `sepolia.basescan.org` transaction URL. The server records settlement metadata (tool, price, network, payer, transaction, outcome) in SQLite when `OnSettlement` fires; it stores no prompts or tool arguments. For a real testnet call, record the transaction hash and keep the transaction URL in your own evidence notes. Do not commit private keys or API tokens.

## known-limits - What the testnet slice does not cover
Summary: The package is unpublished, only exact-scheme fixed prices are implemented, and no mainnet payment or hosted availability guarantee exists.
Sources:
- https://github.com/Egoushka/x402-mcp-dotnet/blob/main/README.md
- https://github.com/Egoushka/x402-mcp-dotnet/blob/main/docs/explanation/payment-checks.md
- https://github.com/Egoushka/x402-mcp-dotnet/blob/main/docs/claims.md

### Body

- `Egoushka.X402.Mcp` 0.1.0 is not published to NuGet; clone the repository and reference the project.
- Only the x402 `exact` scheme is implemented. Usage-based `upto`, subscriptions, accounts and custody are not implemented.
- Mainnet is not supported or approved. This pack is Base Sepolia only until an explicit owner decision records mainnet approval.
- The tool can run before settlement. A duplicate signed payment can execute the tool twice, but only one settlement can succeed and output is withheld when settlement fails.
- MCP hosts do not pay on their own; the paying path is agent code that calls `CallPaidToolAsync`.
- The sample server does not add authentication, rate limiting or a public landing page; put it behind the platform's existing edge/auth policy before exposing it.
- `OnSettlement` receives metadata only. A settlement-hook failure is logged and does not change the paid result.
