---
title: "Troubleshooting"
description: "Fix the errors you can hit with x402-mcp-dotnet: refused payments, missing settings, spend caps, and how to report a problem."
order: 6
section: "Project"
---

Each heading below is what you see. Messages are quoted from the code or from the repo's docs.

## Set X402:PayTo (or env X402__PayTo) to the address that receives payments.

The sample server stops at start-up with this message. It needs the address that receives the money.

Fix: pass the address on the command line, or set the environment variable.

```bash
dotnet run --project samples/PaidMcpServer --urls http://localhost:5000 --X402:PayTo=0xYourAddress
```

In your own server, set `X402McpOptions.PayTo` in `WithX402Payments`, or `PayTo` on each `[PaidTool]`.

## Set X402_PRIVATE_KEY to a Base Sepolia test key.

The sample agent needs a private key in the environment variable `X402_PRIVATE_KEY`. Use a throwaway key that holds only Base Sepolia test funds, and set it in the shell for that one command:

```bash
X402_PRIVATE_KEY=<base sepolia test key> dotnet run --project samples/PayingAgent -- http://localhost:5000/mcp USD
```

## Payment refused: invalid_exact_evm_insufficient_balance

The facilitator accepted the signed payment as well-formed, but the paying wallet holds no USDC on the network. The sample agent prints this line and exits with code 1.

Fix: fund the test key with Base Sepolia USDC from [faucet.circle.com](https://faucet.circle.com), then run it again.

## Payment refused with another reason

The sample agent prints `Payment refused: <reason>`. The reason is the `error` field of the PaymentRequired the server sent back. The server sets it in these cases:

| Reason | Cause and fix |
|---|---|
| `Unsupported x402 version <n>` | The client signed a payment for a version other than 2. Use a client that speaks the x402 v2 MCP transport. |
| `Payment payload resource does not match the requested tool` | The payment was signed for a different tool. A payment is only valid for `mcp://tool/<name>`. Sign a new one for this tool. |
| `No matching payment requirements found for the provided payload` | The price, asset, network or recipient in the payment differs from what the server asks, or the authorization does not pay the recipient the exact amount. Ask for the price again and sign what the server asked. |
| `Authorization expired: validBefore <t> is in the past` | The signed authorization ran out before it arrived. Check that both machines' clocks are right. `MaxTimeoutSeconds` (default 60) is how long a signed authorization may take to arrive. |
| `Authorization not yet valid: validAfter <t> is in the future` | The authorization starts later than the server's clock. Check the clocks. |
| `Malformed x402 payment payload` | `_meta["x402/payment"]` could not be read. Build it with `CallPaidToolAsync` or `CreatePaymentAsync`. |
| `Settlement failed` (with a reason after a colon) | The facilitator verified the payment but could not settle it. The tool ran, but its output is withheld and you are not charged. Read the reason and call again. |
| any other text | The facilitator rejected the payment during verification. The text is the facilitator's reason. |

## Wallet on eip155:84532 has no allowance for any requirement of mcp://tool/nbu_rate.

`CallPaidToolAsync` throws `X402PaymentException` with this message (your network and tool name will differ). The server's price is outside what the wallet may pay: a different asset or network, or more than `MaxPerRequestAllowance` or `TotalAllowance`.

Fix: check `AssetAllowances` on the wallet. The asset must match the server's, and the allowances must cover the price. In the sample agent they are 10000 atomic units (0.01 USDC) for `X402McpOptions.BaseSepoliaUsdc`. The exception's `PaymentRequired` property holds what the server asked for.

## Payment of 20000 is over the per-call cap of 10000.

`CallPaidToolAsync` with an `X402SpendLimiter` throws `X402PaymentException` before it signs anything. Three messages are the same kind:

- `Payment of <n> is over the per-call cap of <cap>.`
- `Payment of <n> would take today's spend from <today> over the per-day cap of <cap>.`
- `Payment of <n> would take spend on '<server>' from <spent> over the per-server cap of <cap>.`

Fix: the cap did its job. Raise the cap in `X402SpendLimits` if you meant to allow the price. The per-day cap frees up as payments age past 24 hours. The per-server cap lasts as long as the limiter. Remember that a call that fails after signing still counts, and that the totals reset when the process restarts.

## Server asked for asset <asset>; this limiter only allows <asset>.

The `Asset` you set on `X402SpendLimits` is not the asset the server asks for. The call is refused so amounts in different assets are never mixed. Fix: use the right asset, or a separate limiter per asset.

## Server asked for an unreadable amount '<amount>'.

With a limiter, the server's `amount` is not a plain non-negative integer, so the limiter cannot count it. The call is refused. The server is misconfigured or not following the x402 spec; check its `[PaidTool]` amounts.

## Paid tool 'nbu_rate' has no PayTo address

A caller reached a paid tool, and neither `X402McpOptions.PayTo` nor the tool's `[PaidTool(PayTo = ...)]` is set. Fix: set one of them. The message comes from the server's exception, so look in the server's logs; what an MCP client sees for an exception is up to the MCP SDK and is not verified here.

## Paid tool 'nbu_rate' has no network: asset ... is unknown, so set a Network explicitly.

The asset address is not one the package knows, and no network is set. Fix: set `Network` (a CAIP-2 id such as `eip155:84532`) on `X402McpOptions` or on the `[PaidTool]`.

## The facilitator URL has no trailing slash

Without a trailing slash, the HTTP client drops the last path segment of the base address (a comment in the sample code says so), so requests may go to the wrong path. The resulting error text is not verified. Fix: end the URL with `/`, as in `https://x402.org/facilitator/`.

## An argument error, and no charge

If the tool throws or returns `isError`, nothing is settled and the agent is not charged. For the sample tool `nbu_rate`, an unknown currency gives `NBU publishes no rate for '<code>'.` Fix: use an ISO 4217 code the National Bank of Ukraine publishes.

## The package is not found on NuGet

Package `Egoushka.X402.Mcp` is not published yet. Use the clone and `dotnet add reference` route in the [Quickstart](quickstart.md). The release workflow is in the repo and runs on a `v*` tag.

## Report a problem

Open an issue at [github.com/Egoushka/x402-mcp-dotnet/issues/new/choose](https://github.com/Egoushka/x402-mcp-dotnet/issues/new/choose). The repo has no issue forms, so open a blank issue. Include:

- the version (the package version, or the commit of your clone) and the .NET version from `dotnet --version`;
- your OS;
- what you ran and the full output or exception, with any private key, address you want kept private and token removed;
- whether the server was your own or the sample, and which facilitator URL it used.

Never paste a private key into an issue.
