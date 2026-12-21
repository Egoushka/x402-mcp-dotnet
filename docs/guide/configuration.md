---
title: "Configuration"
description: "Every server option, [PaidTool] property, client wallet allowance, spend cap and sample setting in x402-mcp-dotnet."
order: 3
section: "Reference"
---

This page lists every setting the library reads. There are no environment variables or config files in the library itself: you set options in code. The sample projects read a few settings from configuration and the environment; they are listed at the end.

## Server options

`WithX402Payments(o => ...)` takes an `X402McpOptions`. These are the server-wide defaults for every paid tool.

| Property | Default | Meaning |
|---|---|---|
| `PayTo` | none | Address that receives payments. Set it here or on every `[PaidTool]`. |
| `Asset` | `X402McpOptions.BaseSepoliaUsdc` (`0x036CbD53842c5426634e7929541eC2318f3dCF7e`) | Token contract address. The default is USDC on Base Sepolia, the x402 testnet. |
| `Network` | from the asset's known network | CAIP-2 network id, for example `eip155:84532`. |
| `MaxTimeoutSeconds` | `60` | How long a signed authorization may take to arrive. |
| `OnSettlement` | none | Optional `Func<X402SettlementRecord, CancellationToken, ValueTask>` receipt hook called with settlement metadata only. |

The server needs a facilitator client. Register one with `builder.Services.WithHttpFacilitator("https://x402.org/facilitator/")`. That URL is the testnet facilitator; keep the trailing slash, or the HTTP client drops the last path segment.

## `[PaidTool]`

The attribute goes on a tool method or on a whole tool class. The constructor argument is the price. Properties you leave unset fall back to the server options above.

| Property | Meaning |
|---|---|
| `Amount` (constructor) | Price per call in atomic units of the asset. `"10000"` is 0.01 USDC, because USDC has 6 decimals. |
| `Asset` | Token contract address. |
| `PayTo` | Address that receives the payment. |
| `Network` | CAIP-2 network id, for example `eip155:84532`. Defaults to the asset's known network. |
| `Description` | What the payer is buying. Defaults to the tool's own description, then to the tool name. |

Example with a per-tool recipient:

```csharp
[McpServerTool(Name = "forecast"), PaidTool("10000", PayTo = "0xOtherAddress")]
public static Task<string> Forecast(string city) => ...;
```

A paid tool needs a recipient and a network when a call arrives. If `PayTo` is set nowhere, the call fails with `Paid tool '<name>' has no PayTo address`. If the asset is not one the package knows and no `Network` is set, it fails with `Paid tool '<name>' has no network`. See [Troubleshooting](troubleshooting.md).

## Client: calling a paid tool

```csharp
using X402.Mcp;
using X402.Mcp.Client;

var wallet = new EVMWallet(privateKey, "eip155:84532", 84532)
{
    AssetAllowances = [new AssetAllowance { Asset = X402McpOptions.BaseSepoliaUsdc, TotalAllowance = 10_000, MaxPerRequestAllowance = 10_000 }],
};

var result = await mcpClient.CallPaidToolAsync("nbu_rate", args, wallet);
var receipt = result.GetPaymentSettlement();  // transaction hash, payer, network
var refusal = result.GetPaymentRequired();    // non-null when the server refused the payment
```

`CallPaidToolAsync` calls the tool once. If the server answers with a price, it signs a payment and calls again with the payment attached. A free tool costs one round trip, a paid tool two. It pays only within the wallet's allowances; otherwise it throws `X402PaymentException`.

`EVMWallet` and `AssetAllowance` come from [michielpost/x402-dotnet](https://github.com/michielpost/x402-dotnet). The three constructor arguments are the private key, the CAIP-2 network id and the chain id. `TotalAllowance` and `MaxPerRequestAllowance` are in atomic units.

## Client: spend caps

Wallet allowances are per wallet. For caps that live in your agent, pass an `X402SpendLimiter` and a `serverKey`:

```csharp
var limiter = new X402SpendLimiter(new X402SpendLimits
{
    PerCall = 10_000,      // most one payment may cost
    PerDay = 500_000,      // most all payments may cost in any rolling 24 hours
    PerServer = 2_000_000, // most all payments to one server may cost, over the limiter's lifetime
});

var result = await mcpClient.CallPaidToolAsync("nbu_rate", args, wallet, limiter, "nbu");
```

| `X402SpendLimits` property | Meaning |
|---|---|
| `PerCall` | Most one payment may cost. `null` means no cap. |
| `PerDay` | Most all payments may cost in any rolling 24 hours. |
| `PerServer` | Most all payments to one `serverKey` may cost over the limiter's lifetime. |
| `Asset` | When set, payments in any other asset (contract address, case-insensitive) are refused. |

All amounts are in the asset's smallest unit and must not be negative; a negative cap throws `ArgumentOutOfRangeException` ("Caps must not be negative."). A payment over any cap throws `X402PaymentException` before anything is signed.

Four rules to know:

- Take `serverKey` from your own config, not from the server's self-reported name, or a hostile server can dodge its cap. It must not be empty.
- The caps count payments signed, not settled. A paid call that fails after signing still counts.
- Amounts are summed in one asset. Use one limiter per asset, or set `Asset`.
- State is in memory and resets when the process restarts.

## Samples: settings they read

| Sample | Setting | Default | Meaning |
|---|---|---|---|
| `samples/PaidMcpServer` | `X402:PayTo` (or env `X402__PayTo`, or `--X402:PayTo=...`) | none, required | Address that receives payments. |
| `samples/PaidMcpServer` | `X402:FacilitatorUrl` | `https://x402.org/facilitator/` | Facilitator URL. Keep the trailing slash. |
| `samples/PayingAgent` | `X402_PRIVATE_KEY` (environment) | none, required | A Base Sepolia test key holding test USDC. |
| `samples/PayingAgent` | first argument | `http://localhost:5000/mcp` | MCP server URL. |
| `samples/PayingAgent` | second argument | `USD` | Currency code passed to `nbu_rate`. |
| `samples/SetupPackServer` | `X402:PayTo` (or env `X402__PayTo`) | none, required | Receiving address; blank values are rejected. Asset and network are pinned to Base Sepolia USDC. |
| `samples/SetupPackServer` | `X402:FacilitatorUrl` | `https://x402.org/facilitator/` | Absolute https facilitator URL. Keep the trailing slash. |
| `samples/SetupPackServer` | `X402:PackPath` | `packs/x402-mcp-setup.md` beside the binary | Setup pack Markdown file. |
| `samples/SetupPackServer` | `X402:ReceiptsPath` | `data/receipts.db` | SQLite file for settlement metadata only. |
| `samples/SetupPackAgent` | `X402_PRIVATE_KEY` (environment) | none, required | A Base Sepolia test key holding test USDC. |
| `samples/SetupPackAgent` | first argument | `http://localhost:5000/mcp` | MCP server URL. |
| `samples/SetupPackAgent` | second argument | `dotnet-server` | Pack slice passed to `pack_compose`. |

The sample agents cap themselves at 0.01 USDC per call through the wallet allowance. Sources: [the server sample](../../samples/PaidMcpServer/Program.cs), [the agent sample](../../samples/PayingAgent/Program.cs), [the setup pack server](../../samples/SetupPackServer/Program.cs) and [the setup pack agent](../../samples/SetupPackAgent/Program.cs).
