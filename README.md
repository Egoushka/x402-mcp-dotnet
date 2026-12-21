<picture>
  <source media="(prefers-color-scheme: dark)" srcset=".github/readme/banner-dark.svg">
  <img alt="x402-mcp-dotnet: Paid MCP tools for .NET: mark a tool [PaidTool] and an AI agent pays for each call in USDC before it runs." src=".github/readme/banner-light.svg" width="100%">
</picture>

<p>
  <a href="https://github.com/Egoushka/x402-mcp-dotnet/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/Egoushka/x402-mcp-dotnet/actions/workflows/ci.yml/badge.svg"></a>
  <a href="LICENSE"><img alt="Licence: MIT" src="https://img.shields.io/badge/licence-MIT-5f5a51"></a>
</p>

Paid MCP tools for .NET: mark a tool [PaidTool] and an AI agent pays for each call in USDC before it runs.

<!-- readme:status:start -->
**Active**. I work on it this month.
<!-- readme:status:end -->

<picture>
  <source media="(prefers-color-scheme: dark)" srcset=".github/readme/demo-dark.svg">
  <img alt="Terminal recording: the sample server and agent against the public x402.org testnet facilitator" src=".github/readme/demo-light.svg">
</picture>

<sub>Recorded by readme-kit from the two <a href="samples">samples</a>: a fresh, empty test wallet signs a payment, the
public x402.org testnet facilitator refuses it for lack of funds, and the paid tool does not run.</sub>

## Who uses it

| Person | Job | Where to start |
|---|---|---|
| .NET MCP server author | Charge per call for a tool without accounts or API keys | Add `[PaidTool("1000")]` and `.WithX402Payments(...)` ([server reference](docs/reference/server.md)) |
| .NET agent author | Pay for an MCP tool call only when asked, within spend limits | `CallPaidToolAsync(...)` with an `EVMWallet` and optional `X402SpendLimiter` ([client reference](docs/reference/client.md)) |
| Evaluator | See the price-demand flow locally with no wallet, funds, or network | Run the in-process hello example or the tests ([quickstart](#start-in-minutes)) |

## Quickstart

Requires the .NET SDK `10.0.405` (`global.json` pins `10.0.405`, roll-forward `latestFeature`; library target: `net10.0`, source: `global.json`, `Directory.Build.props`).

The package (`Egoushka.X402.Mcp`, version `0.1.0`, source: `src/X402.Mcp/X402.Mcp.csproj`) is not published to NuGet yet. Clone the repo to run locally:

```sh
git clone https://github.com/Egoushka/x402-mcp-dotnet
cd x402-mcp-dotnet
dotnet test
```

This runs the automated tests: a real MCP client and server in one process, a real EVM key signing each payment, and a fake facilitator. It needs no wallet, no funds, and no network (fixture: `tests/X402.Mcp.Tests/McpServerFixture.cs`).

For a no-network walkthrough that shows the price a paid tool asks for, read [`examples/hello/Program.cs`](examples/hello/Program.cs). Expected shape of output (source: `examples/hello/Program.cs`):

```text
paid tool answered without payment: IsError=True
{"x402Version":2,"error":"Payment required to access this resource", ...}
```

### Use it in your own project

Until the first NuGet release, reference the project from a clone:

```text
dotnet add reference path/to/x402-mcp-dotnet/src/X402.Mcp/X402.Mcp.csproj
```

Server (minimal):

```csharp
builder.Services.WithHttpFacilitator("https://x402.org/facilitator/");
builder.Services.AddMcpServer()
    .WithHttpTransport()
    .WithTools<RateTools>()
    .WithX402Payments(o => o.PayTo = "0xYourAddress");

[McpServerToolType]
public sealed class RateTools
{
    [McpServerTool(Name = "nbu_rate"), PaidTool("1000")] // 1000 atomic units = 0.001 USDC (USDC has 6 decimals)
    public static Task<string> NbuRate(string currency) => ...;
}
```

Agent (pays only when the server asks):

```csharp
var result = await mcpClient.CallPaidToolAsync("nbu_rate", args, wallet);
var receipt = result.GetPaymentSettlement(); // transaction hash, payer, network
```

For a real testnet call (needs a Base Sepolia test key with test USDC and a receiving address), see [Run the samples](docs/how-to/run-the-samples.md).

## Free setup pack and sample server

The free, MIT-licensed [`packs/x402-mcp-setup.md`](packs/x402-mcp-setup.md) is a short, pinned setup pack for .NET server and agent authors, with commands, checks, sources and known limits. `samples/SetupPackServer` serves `pack_list` and `pack_search` as free MCP tools and `pack_compose` as one Base Sepolia testnet paid tool (`1000` atomic USDC = 0.001 USDC per slice); `samples/SetupPackAgent` calls `pack_compose` with a funded test key. The server records settlement metadata in SQLite through `X402McpOptions.OnSettlement`; no prompts, tool arguments or payment payloads are stored.

## What it does

- **Paid tools with one attribute.** `[PaidTool("1000")]` on a tool charges 0.001 USDC per call; tools without it
  stay free. Price, asset, recipient and network can be set per tool.
- **A paying client.** `CallPaidToolAsync` pays only when the server asks, and only within the wallet's allowances.
  Pass an `X402SpendLimiter` for per-call, per-day and per-server caps.
- **No charge for failed work.** If the tool throws or returns an error, nothing is settled.
- **No keys on the server.** The payer signs; a facilitator (an x402 service that checks and submits payments)
  moves the USDC on chain.

It implements the [x402 v2 MCP transport](https://github.com/coinbase/x402/blob/main/specs/transports-v2/mcp.md)
for the official [ModelContextProtocol C# SDK](https://github.com/modelcontextprotocol/csharp-sdk), on top of
[michielpost/x402-dotnet](https://github.com/michielpost/x402-dotnet) for the protocol types, the facilitator
client and the EVM wallet.

## Measured

| Claim | Source | Checked | Status |
|---|---|---|---|
| 30 automated test methods (32 cases) cover paid, free, refused, failed-tool, spend-cap, settlement hooks and the setup pack sample | `grep -c "^\s*\[Fact\]\|\[Theory\]" tests/X402.Mcp.Tests/PaidToolTests.cs tests/X402.Mcp.Tests/SpendLimitTests.cs tests/X402.Mcp.Tests/SetupPackTests.cs` (result: `30`) | 2026-12-21 | reproduced (count only) |
| Tests run in process with a fake facilitator (no wallet/funds/network) | `dotnet test` in a copied worktree on SDK `10.0.404` | 2026-12-21 | 32 passed, 0 failed, 0 skipped |
| Library target is `net10.0`; SDK pinned to `10.0.405` with `latestFeature` roll-forward | `Directory.Build.props`, `global.json` | 2026-12-19 | reproduced from files |
| Package id `Egoushka.X402.Mcp`, version `0.1.0`, not on NuGet | `src/X402.Mcp/X402.Mcp.csproj` | 2026-12-19 | reproduced from file |

More detail: [docs/claims.md](docs/claims.md).

Not measured:
- `dotnet test` pass with the pinned `10.0.405` SDK on a clean machine. Measure with: `dotnet test` (local worktree copy on SDK `10.0.404`: 32 passed on 2026-12-21).
- End-to-end settlement on a real testnet facilitator. Measure with: run `samples/SetupPackServer` + `samples/SetupPackAgent` (or `samples/PaidMcpServer` + `samples/PayingAgent`) against the public x402.org facilitator with a funded Base Sepolia test key; record the transaction hash.
- Mainnet settlement. Not done. Measure with the same flow on a mainnet facilitator with real USDC.
- Performance/latency overhead of payment checks. Measure with a fixed-iteration benchmark comparing a paid and a free tool call.
- Compatibility with specific MCP hosts as payers. The library provides agent-side payment code (`CallPaidToolAsync`), not MCP-host integration.

## What it does not do

- Only the `exact` payment scheme is implemented (fixed price per call). The `upto` scheme (charge by usage) is not implemented (tracked: [issue 9](https://github.com/Egoushka/x402-mcp-dotnet/issues/9)).
- No mainnet run has been recorded. The code has been tested against the public x402.org testnet facilitator up to verification, and end to end against a fake facilitator (source: `docs/guide/how-it-works.md`, `docs/explanation/payment-checks.md`).
- MCP hosts do not pay on their own. The paying side is agent code that calls `CallPaidToolAsync`.
- A tool runs before settlement. If two calls race with the same signed payment, both can run, but only the first settles and gets the output (source: `docs/explanation/payment-checks.md`).
- Client spend caps are in memory and count payments signed, not settled; they reset when the process restarts (source: `docs/reference/client.md`).

## How it works

```mermaid
sequenceDiagram
  participant A as Agent
  participant S as MCP server
  participant F as Facilitator
  A->>S: tools/call
  S-->>A: PaymentRequired (price, asset, payTo)
  Note over A: sign EIP-3009 USDC authorization
  A->>S: tools/call + _meta["x402/payment"]
  S->>F: verify
  Note over S: run the tool
  S->>F: settle
  S-->>A: result + _meta["x402/payment-response"]
```

A call to a paid tool without payment returns an MCP error result whose `structuredContent` contains the x402 `PaymentRequired` (price, asset, network, recipient). The client signs an EIP-3009 authorization (a signed "move this much USDC to that address" message) and retries with the payment in `_meta["x402/payment"]`. The server checks that the payment matches the tool, price, asset, network, and recipient exactly, asks the facilitator to verify it, runs the tool, and settles only if the tool succeeded. If settlement fails, the tool output is withheld. The receipt is returned in `_meta["x402/payment-response"]`.

## Status

Preview / pre-release (0.1.0, not published to NuGet). Last checked: 2026-12-19. CI runs on pull requests (`.github/workflows/ci.yml`); NuGet publish runs on `v*` tags (`.github/workflows/release.yml`).

## Help and feedback

- [Quickstart](docs/guide/quickstart.md)
- [Configuration](docs/guide/configuration.md)
- [Server reference](docs/reference/server.md)
- [Client reference](docs/reference/client.md)
- [MCP wire format](docs/guide/mcp.md)
- [What the server checks](docs/explanation/payment-checks.md)
- [Run the samples](docs/how-to/run-the-samples.md)
- [Troubleshooting](docs/guide/troubleshooting.md)
- [Claims and evidence](docs/claims.md)

Report a bug: [open an issue](https://github.com/Egoushka/x402-mcp-dotnet/issues/new/choose). Include version/commit, .NET version (`dotnet --version`), OS, command run, full output (remove private keys), and facilitator URL.

Security problems: follow the [security policy](https://github.com/Egoushka/x402-mcp-dotnet/security/policy), not a public issue.

## Licence

[MIT](LICENSE)
