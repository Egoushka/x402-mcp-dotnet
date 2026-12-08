---
title: "x402-mcp-dotnet"
description: "Paid MCP tools for .NET: mark a tool [PaidTool] and an AI agent pays for each call in USDC before it runs."
order: 1
section: "Get started"
---

x402-mcp-dotnet lets a .NET MCP server charge for a tool call. You put one attribute on a tool. A caller that has not paid gets a price. A caller that pays gets the result.

## What it is

A .NET library (package id `Egoushka.X402.Mcp`, namespace `X402.Mcp`, target `net10.0`) that adds payment to the official [ModelContextProtocol C# SDK](https://github.com/modelcontextprotocol/csharp-sdk). It follows the [x402 v2 MCP transport](https://github.com/coinbase/x402/blob/main/specs/transports-v2/mcp.md). [x402](https://www.x402.org) is a protocol for paying per request with a stablecoin: the server answers "payment required" with a price, and the client retries with a signed payment.

It has two halves:

- **Server side.** `[PaidTool("1000")]` on a tool method or class charges 1000 atomic units of the asset per call (0.001 USDC). Tools without the attribute stay free. The server checks the payment, runs the tool, and settles the payment only if the tool succeeded. A failed tool is not charged.
- **Client side.** `CallPaidToolAsync` calls a tool, pays only when the server asks, and only within the wallet's allowances. An optional `X402SpendLimiter` adds per-call, per-day and per-server caps.

The server holds no key. The payer signs a transfer authorization, and a facilitator (an x402 service that checks and submits payments) moves the USDC on chain. Protocol types, the facilitator client and the EVM wallet come from [michielpost/x402-dotnet](https://github.com/michielpost/x402-dotnet).

## Who it is for

You write a .NET MCP server and want agents to pay per call without an account or an API key. Or you write a .NET agent that should pay for tools within limits you set.

## What it is not

- Not on NuGet yet. Until the first release you reference the project from a clone ([Quickstart](quickstart.md)).
- Not a payment service. You need a facilitator URL and an address that receives the money.
- Only the `exact` scheme (a fixed price per call). The `upto` scheme (charge by usage) is not built; it is tracked in [issue 9](https://github.com/Egoushka/x402-mcp-dotnet/issues/9).
- Not tested on mainnet. It was tested against the public x402.org testnet facilitator up to verification, and end to end against a mock facilitator ([How it works](how-it-works.md)).
- Not a payer for MCP hosts. Whether a given MCP host pays x402 on its own is up to that host. The paying side here is your own agent code.

## Where to go next

- [Quickstart](quickstart.md): install, run the sample server, call it.
- [Configuration](configuration.md): every option, attribute property and client setting.
- [MCP tools and wire format](mcp.md): what an MCP client sees for a paid tool.
- [How it works](how-it-works.md): what the server checks, and the known limits.
- [Troubleshooting](troubleshooting.md): the errors you can hit, and how to report a problem.
