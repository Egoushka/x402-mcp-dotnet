<picture>
  <source media="(max-width: 600px)" srcset=".github/readme/welcome-phone.svg">
  <img alt="A vending machine for tools. An agent asks, the machine asks for a tenth of a cent, the agent pays and the tool runs, with a receipt. If the tool fails, nothing is taken. Play money only: it works on a test network." src=".github/readme/welcome.svg" width="100%">
</picture>

<p>
  <a href="https://github.com/Egoushka/x402-mcp-dotnet/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/Egoushka/x402-mcp-dotnet/actions/workflows/ci.yml/badge.svg"></a>
  <a href="LICENSE"><img alt="Licence: MIT" src="https://img.shields.io/badge/licence-MIT-5f5a51"></a>
</p>

Charge for a tool on your .NET MCP server, one call at a time, and let an agent pay for it within a budget.

**Status:** preview, for the Base Sepolia test network. Not on NuGet yet; use it from a clone.

## What you can sell, and what an agent can buy

- **Put a price on one tool.** Add `[PaidTool("1000")]` to a method of your .NET MCP server and it costs 0.001 USDC per call. The tools next to it stay free. Buyers need no account and no API key from you.
- **Sell things too small for a subscription.** One exchange rate, one page of a guide, one report. The [setup pack server](samples/SetupPackServer) sells a document by the section and keeps the receipts in SQLite.
- **Let an agent pay without handing it your wallet.** Set the most it may spend per call, per day and per server. A payment over the limit is refused before anything is signed.
- **Charge only for work that was done.** If the tool fails, the payment is not collected.
- **Give each customer or tool its own terms.** Price, coin, receiving address and network can differ per tool, and `OnSettlement` runs your own code after each payment.

## An agent with a budget

[samples/BudgetedAgent](samples/BudgetedAgent/Program.cs) runs a server and an agent in one process. The agent may spend 0.001 USDC per call and 0.003 per day. It needs no wallet, no coins and no network: the signatures and price checks are real, and a small local class stands in for the service that moves the money.

```sh
dotnet run --project samples/BudgetedAgent
```

```
forecast Lviv: sun in Lviv, money taken: yes
broken Kyiv: failed, money taken: no
forecast Odesa: sun in Odesa, money taken: yes
forecast Poltava: not paid, Payment of 1000 would take today's spend from 3000 over the per-day cap of 3000.
storm_report Lviv: not paid, Payment of 5000 is over the per-call cap of 1000.
payments settled: 2, counted against the budget: 3000 of 3000
```

The failed call took no money but still counts against the day, because the agent had signed for it. The limit errs on the careful side.

## Quickstart

You need git and the .NET 10 SDK (10.0.405 or a later 10.0 version).

```sh
git clone https://github.com/Egoushka/x402-mcp-dotnet
cd x402-mcp-dotnet
dotnet run --project samples/BudgetedAgent
dotnet test
```

### Add it to your project

```text
dotnet add reference path/to/x402-mcp-dotnet/src/X402.Mcp/X402.Mcp.csproj
```

The server, with your receiving address in place of `0xYourAddress`:

```csharp
builder.Services.WithHttpFacilitator("https://x402.org/facilitator/");
builder.Services.AddMcpServer()
    .WithHttpTransport()
    .WithTools<RateTools>()
    .WithX402Payments(o => o.PayTo = "0xYourAddress");

[McpServerToolType]
public sealed class RateTools
{
    [McpServerTool(Name = "nbu_rate"), PaidTool("1000")] // 0.001 USDC: the coin has 6 decimals
    public static Task<string> NbuRate(string currency) => ...;
}
```

The agent, with a budget:

```csharp
var budget = new X402SpendLimiter(new X402SpendLimits { PerCall = 1_000, PerDay = 50_000 });
var result = await mcpClient.CallPaidToolAsync("nbu_rate", args, wallet, budget, "rates");
var receipt = result.GetPaymentSettlement(); // transaction, payer, network
```

To see it talk to the public test service, follow [Run the samples](docs/how-to/run-the-samples.md).

<picture>
  <source media="(prefers-color-scheme: dark)" srcset=".github/readme/demo-dark.svg">
  <img alt="Terminal recording: the sample server and agent against the public x402.org testnet facilitator" src=".github/readme/demo-light.svg">
</picture>

<sub>Recorded by readme-kit from the two <a href="samples">samples</a>: a fresh, empty test wallet signs a payment, the
public x402.org testnet facilitator refuses it for lack of funds, and the paid tool does not run.</sub>

## What it does

x402 is an open way to pay inside a web request, named after HTTP status 402, "Payment Required". This library brings it to MCP, the protocol agents use to call tools.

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

The first call comes back with a price. The agent's code signs a permission to move that amount, once, to that address, and calls again. A facilitator (a service that checks payments and sends them to the chain) confirms the signature, the tool runs, and the payment is collected. Your server never holds a private key.

It implements the [x402 v2 transport for MCP](https://github.com/coinbase/x402/blob/main/specs/transports-v2/mcp.md) on the official [C# SDK](https://github.com/modelcontextprotocol/csharp-sdk), with protocol types and wallet from [x402-dotnet](https://github.com/michielpost/x402-dotnet).

## What it does not do

- No payment has been collected on a real chain yet. The public test service has checked its signatures; the full round has run only with the local stand-in.
- One fixed price per call. Paying by usage is not there yet.
- Chat apps do not pay by themselves. The paying side is your agent code.
- The tool runs before the payment is collected. If two calls race with the same signed payment, both can run, and only one gets its answer ([payment checks](docs/explanation/payment-checks.md)).
- Spending limits live in memory and start again when the agent restarts.

## Where it is going

| | State | Source |
|---|---|---|
| Fixed prices, limits for agents, receipts | Works today, on the test network | [samples](samples) |
| Pay by usage: agree on a maximum, charge what was used | Planned | [issue 9](https://github.com/Egoushka/x402-mcp-dotnet/issues/9) |
| A NuGet package | Planned: the release job is written and waits for the first version tag | [release.yml](.github/workflows/release.yml) |
| A full paid round on the public test network, recorded | Planned | [docs/claims.md](docs/claims.md) |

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
