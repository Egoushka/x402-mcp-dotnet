---
title: "MCP tools and wire format"
description: "What an MCP client sees for a paid tool: the price result, the payment in _meta, the receipt, and the sample server's tools."
order: 4
section: "Reference"
---

x402-mcp-dotnet is a library, so the tools your server exposes are the ones you write. This page says what changes for an MCP client when a tool is paid. It follows the [x402 v2 MCP transport](https://github.com/coinbase/x402/blob/main/specs/transports-v2/mcp.md); the constants are in [X402McpProtocol.cs](../../src/X402.Mcp/X402McpProtocol.cs).

## What a client sees

A paid tool looks like any other tool in `tools/list`. The payment rides on `tools/call`:

1. The client calls the tool with no payment. The server does not run it. It answers with an MCP error result (`isError: true`) whose `structuredContent` is the x402 PaymentRequired. The same JSON is also in `content[0].text`.
2. The client signs a payment and calls the tool again with the payment in `_meta["x402/payment"]`.
3. The server checks the payment, runs the tool and settles. The result carries the receipt in `_meta["x402/payment-response"]`.

Free tools, and tools without `[PaidTool]`, answer on the first call.

### The price result

`structuredContent` of the first answer has these fields:

| Field | Meaning |
|---|---|
| `x402Version` | `2`. |
| `error` | `Payment required to access this resource` for an unpaid call. Later calls put the refusal reason here. |
| `resource.url` | `mcp://tool/<tool name>`. The payment is only valid for this tool. |
| `resource.description` | The `Description` of the `[PaidTool]`, or the tool's own description, or its name. |
| `accepts[]` | One requirement: `scheme` (`exact`), `network`, `amount`, `asset`, `payTo`, `maxTimeoutSeconds` and `extra` (the token's name and version, when the asset is known). |

### The payment

`_meta["x402/payment"]` holds the signed payload: an EIP-3009 transfer authorization (a signed "move this much USDC to that address" message), the requirement the client accepted, and the `resource`. The server rejects a payment that does not match the tool, price, asset, network and recipient exactly. The reasons are listed in [How it works](how-it-works.md).

### The receipt

`_meta["x402/payment-response"]` holds the settlement: whether it succeeded, the transaction hash, the payer and the network. In .NET, `result.GetPaymentSettlement()` reads it, and `result.GetPaymentRequired()` reads the price result.

Any MCP client that speaks this transport can pay. The library's own client side is `CallPaidToolAsync` ([Configuration](configuration.md)).

## Tools in the sample server

`samples/PaidMcpServer` exposes two tools over HTTP at `/mcp`. The source is [RateTools.cs](../../samples/PaidMcpServer/RateTools.cs).

| Tool | Price | Argument | Returns |
|---|---|---|---|
| `ping` | free | none | `pong`. |
| `nbu_rate` | 1000 atomic units (0.001 USDC) | `currency`: an ISO 4217 code such as `USD` or `EUR` | The official National Bank of Ukraine rate of that currency to UAH, for example `1 USD = <rate> UAH on <date>`. |

`nbu_rate` fetches the rate from `bank.gov.ua`. For a code the bank does not publish it throws `NBU publishes no rate for '<code>'.` The tool then fails, so nothing is charged.
