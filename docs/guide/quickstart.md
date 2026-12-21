---
title: "Quickstart"
description: "Install x402-mcp-dotnet from a clone, run the sample paid MCP server, and see a tool ask for payment."
order: 2
section: "Get started"
---

This page takes you from nothing to a paid tool that asks for payment, then to a paid call on the Base Sepolia testnet.

## Prerequisites

- The .NET SDK `10.0.405` or newer in the `10.0` feature band. The repo's `global.json` pins `10.0.405` and rolls forward to a later feature band (`latestFeature`). The library targets `net10.0`.
- `git`.
- For the paid call at the end: a Base Sepolia test key, funded with test USDC from [faucet.circle.com](https://faucet.circle.com). Use a throwaway key that holds only test funds.

## Install

The package is not on NuGet yet (package id `Egoushka.X402.Mcp`). Clone the repo and reference the project:

```bash
git clone https://github.com/Egoushka/x402-mcp-dotnet
dotnet add reference x402-mcp-dotnet/src/X402.Mcp/X402.Mcp.csproj
```

Run `dotnet add reference` from your own project's directory.

## Make a tool paid

Register a facilitator, the MCP server, your tools and the payment filter. Mark a tool with `[PaidTool]`:

```csharp
using x402;
using X402.Mcp;

builder.Services.WithHttpFacilitator("https://x402.org/facilitator/");
builder.Services.AddMcpServer()
    .WithHttpTransport()
    .WithTools<RateTools>()
    .WithX402Payments(o => o.PayTo = "0xYourAddress");

[McpServerToolType]
public sealed class RateTools
{
    [McpServerTool(Name = "nbu_rate"), PaidTool("1000")] // 0.001 USDC per call
    public static Task<string> NbuRate(string currency) => ...;
}
```

Keep the trailing slash on the facilitator URL. `PayTo` is the address that receives the money. `1000` is in atomic units: USDC has 6 decimals, so `1000` is 0.001 USDC.

## First run: the sample server

The repo ships a working server in `samples/PaidMcpServer` and an agent in `samples/PayingAgent`. From the clone:

```bash
dotnet run --project samples/PaidMcpServer --urls http://localhost:5000 --X402:PayTo=0xYourAddress
```

The server serves MCP over HTTP at `http://localhost:5000/mcp`. It has two tools: `ping` (free) and `nbu_rate` (0.001 USDC, the official National Bank of Ukraine exchange rate of a currency to UAH).

In a second terminal, run the agent with your test key:

```bash
X402_PRIVATE_KEY=<base sepolia test key> dotnet run --project samples/PayingAgent -- http://localhost:5000/mcp USD
```

## How you know it worked

The agent prints the price first, then the result and the receipt:

```text
Paying from 0x...
Server asks 1000 atomic units of <asset name> on eip155:84532 for mcp://tool/nbu_rate
1 USD = ... UAH on ...
Paid: https://sepolia.basescan.org/tx/0x...
```

The first line proves the server refused the unpaid call and named a price. The `Paid:` line is the settlement receipt: open it on a block explorer to see the transfer.

If the wallet holds no test USDC, the agent prints `Payment refused: invalid_exact_evm_insufficient_balance` and exits with code 1. That still shows the payment was signed and accepted as well-formed. Fund the key and run it again.

To check the library without a wallet or network, run the tests. They start a real MCP client and server in process, sign with a real EVM key and use a fake facilitator:

```bash
dotnet test
```

A green run means the paid, refused, failed-tool and spend-cap paths all work.

## Next

- [Configuration](configuration.md) for price, asset, network and spend caps.
- [Troubleshooting](troubleshooting.md) if a step above failed.
