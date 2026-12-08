---
title: "How it works"
description: "What the server checks before it runs a paid tool, when it charges, and the known limits of x402-mcp-dotnet."
order: 5
section: "Concepts"
---

## The flow

```text
agent                         MCP server                    facilitator
  | tools/call nbu_rate          |                               |
  |----------------------------->|                               |
  |<- PaymentRequired (price)    |                               |
  | sign a USDC authorization    |                               |
  | tools/call + _meta payment   |                               |
  |----------------------------->| verify ---------------------->|
  |                              | run the tool                  |
  |                              | settle ---------------------->|
  |<- result + receipt           |                               |
```

The server never holds a key. The payer signs, and the facilitator submits the transfer on chain.

## What the server checks

Before it calls the facilitator, the server checks that the payment:

- uses x402 version 2;
- is for this tool (`mcp://tool/<name>`);
- matches the price, asset, network and recipient exactly, and the authorization pays that recipient that amount;
- is inside its validity window (`validAfter` has passed, `validBefore` has not).

Then it asks the facilitator to verify the payment, runs the tool, and settles.

| Outcome | What the caller gets | Charged? |
|---|---|---|
| No payment, or an unreadable one | PaymentRequired: `Payment required to access this resource` or `Malformed x402 payment payload`. The tool does not run. | No |
| A check above fails, or the facilitator rejects the payment | PaymentRequired with the reason in `error`. The tool does not run. | No |
| The tool throws or returns an error | The tool's own error. Nothing is settled. | No |
| Settlement fails | PaymentRequired: `Settlement failed` and the reason. The tool's output is withheld. | No |
| Everything succeeds | The tool's result and the receipt. | Yes |

## Limits

- Only the `exact` scheme. `upto` (charge by usage) is the natural next step for LLM-backed tools and is tracked in [issue 9](https://github.com/Egoushka/x402-mcp-dotnet/issues/9).
- A tool runs before settlement. If two calls race with the same signed payment, both run, but only the first one settles and gets the output.
- The paying side is your own agent code using `CallPaidToolAsync`. Whether a given MCP host pays x402 on its own is up to that host.
- Tested against the public x402.org testnet facilitator up to verification, and end to end against x402-dotnet's mock facilitator. No mainnet run yet ([issue 8](https://github.com/Egoushka/x402-mcp-dotnet/issues/8)).
- Client spend caps are in memory and count payments signed, not settled ([Configuration](configuration.md)).

For the facts behind this page, read [the payment processor](../../src/X402.Mcp/Server/X402ToolPaymentProcessor.cs).
