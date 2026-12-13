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

[x402](https://www.x402.org) is a protocol for paying per request with a stablecoin: the server answers "payment
required" with a price, and the client retries with a signed payment. The .NET x402 libraries I found cover HTTP
endpoints. I wanted the same for MCP (Model Context Protocol) tool calls, so an agent can buy one tool call at a
time without an account or an API key.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset=".github/readme/demo-dark.svg">
  <img alt="Terminal recording: the sample server and agent against the public x402.org testnet facilitator" src=".github/readme/demo-light.svg">
</picture>

<sub>Recorded by readme-kit from the two <a href="samples">samples</a>: a fresh, empty test wallet signs a payment, the
public x402.org testnet facilitator refuses it for lack of funds, and the paid tool does not run.</sub>

## Quickstart

You need the .NET 10 SDK. The package is not on NuGet yet (id `Egoushka.X402.Mcp`; the release workflow is in
place), so this clones the repo and runs its tests: a real MCP client and server in one process, a real EVM key
signing each payment, and a fake facilitator, so it needs no wallet, no funds and no account.

```sh
git clone https://github.com/Egoushka/x402-mcp-dotnet && cd x402-mcp-dotnet
dotnet test
```

Dev builds skip the Roslyn analyzers when `DOTNET_FAST_COMPILE=1` (the devbox `dotnet` shim sets it outside CI); `DOTNET_FAST_COMPILE=0 dotnet build` runs them locally. CI always runs them.

### Use it in your project

Until the first release, reference the project from a clone:

```text
dotnet add reference x402-mcp-dotnet/src/X402.Mcp/X402.Mcp.csproj
```

From the first release on, install with `dotnet add package Egoushka.X402.Mcp`. First run, with no wallet and no network:
[examples/hello/Program.cs](examples/hello/Program.cs) starts a paid tool and a client in one process and prints the
price the server asks for. There is no `doctor` command (it is a library); for a bug report, include the output of
`dotnet list package | grep Egoushka.X402.Mcp`.

Server:

```csharp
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

Agent:

```csharp
var result = await mcpClient.CallPaidToolAsync("nbu_rate", args, wallet);
var receipt = result.GetPaymentSettlement(); // tx hash, payer, network
```

### Pay on the testnet

This needs a Base Sepolia test key holding test USDC from [faucet.circle.com](https://faucet.circle.com), and an
address to receive payments. Run the server and the agent in two terminals:

```text
dotnet run --project samples/PaidMcpServer --urls http://localhost:5000 --X402:PayTo=0xYourAddress
X402_PRIVATE_KEY=<base sepolia test key> dotnet run --project samples/PayingAgent -- http://localhost:5000/mcp USD
```

A funded key gets the rate and a link to the transaction on sepolia.basescan.org; [run the samples](docs/how-to/run-the-samples.md)
has the details.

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

## What it does not do

- Only the `exact` scheme: no `upto` (charge by usage).
- No mainnet run yet. It is tested against the public x402.org testnet facilitator up to verification, and end to
  end against a fake facilitator.
- MCP hosts do not pay on their own: the paying side is your agent code calling `CallPaidToolAsync`.
- If two calls race with the same signed payment, both run, but only the first settles and gets the output.

The [limits](docs/explanation/payment-checks.md#limits) say more.

## How it works

```mermaid
sequenceDiagram
  participant A as AI agent
  participant S as MCP server
  participant F as Facilitator
  A->>S: tools/call nbu_rate
  S-->>A: PaymentRequired (price, asset, payTo)
  Note over A: sign a USDC transfer authorization
  A->>S: tools/call + _meta["x402/payment"]
  S->>F: verify
  Note over S: run the tool
  S->>F: settle
  S-->>A: result + _meta["x402/payment-response"] (tx hash)
```

A call to a paid tool without payment gets an MCP error result whose `structuredContent` is the x402
PaymentRequired: price, asset, network and recipient. The client signs an EIP-3009 authorization (a signed
"move this much USDC to that address" message) and repeats the call with it in `_meta["x402/payment"]`.

The server checks the payment is for this tool (`mcp://tool/{name}`) and matches price, asset, network and
recipient exactly, then asks the facilitator to verify it, runs the tool, and settles only if the tool succeeded.
If settlement fails, the tool's output is withheld. The receipt goes back in `_meta["x402/payment-response"]`.

## Docs

The project page: <https://hrabovskyi.online/projects/x402-mcp-dotnet/>.

- [Server reference](docs/reference/server.md): `[PaidTool]` and `X402McpOptions`, every property and default.
- [Client reference](docs/reference/client.md): wallet allowances, `CallPaidToolAsync`, reading receipts and refusals.
- [What the server checks](docs/explanation/payment-checks.md): each failure path and the known limits.
- [Run the samples](docs/how-to/run-the-samples.md): the sample server and agent against the x402.org testnet.

## Help and feedback

- **Something broke or surprised you:** [open an issue](https://github.com/Egoushka/x402-mcp-dotnet/issues/new/choose).
  Say which facilitator you used and paste the `Payment refused: …` reason or the receipt the client printed
  (never a private key).
- **A security problem:** follow the [security policy](https://github.com/Egoushka/x402-mcp-dotnet/security/policy),
  not a public issue.

## Licence

[MIT](LICENSE). Made by [Yehor Hrabovskyi](https://hrabovskyi.online).

## Landing

The maintainer lands changes directly on `main` through a local landing service (merge, test once, then push to GitHub) instead of a pull request; anything touching workflow files, secrets policy or CI guards still goes as a PR. The check is `dotnet test` on the test projects a change affects. A push to `main` runs only `readme.yml`; `ci.yml` is pull-request-only and the NuGet package is published by a `v*` tag, as before. Outside contributors keep using pull requests, which run `ci.yml`. A branch ruleset on `main` requires a pull request from everyone except the repository admin, so a token with write access alone cannot push straight to `main`; the maintainer's landing pushes use the admin bypass.
