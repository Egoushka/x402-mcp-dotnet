# Claims

Each claim here names a source and the date it was checked. Re-run the command to refresh a claim.

| Claim | Source | Last checked | Output / note |
|---|---|---|---|
| 21 automated tests cover paid, free, refused, failed-tool, and spend-cap paths | `grep -c "^\s*\[Fact\]\|\[Theory\]" tests/X402.Mcp.Tests/PaidToolTests.cs tests/X402.Mcp.Tests/SpendLimitTests.cs` | 2026-12-19 | `21` (11 in `PaidToolTests.cs`, 10 in `SpendLimitTests.cs`) |
| Tests run in process with a fake facilitator (no wallet, funds, or network needed) | `tests/X402.Mcp.Tests/McpServerFixture.cs`, `tests/X402.Mcp.Tests/Fakes.cs` | 2026-12-19 | Fixture wires a real MCP client/server in process; facilitator is a fake. Not executed in this README pass because `dotnet` was not available in the editing environment; run `dotnet test` to verify. |
| Library target framework is `net10.0` | `Directory.Build.props` (`TargetFramework`) | 2026-12-19 | `net10.0` |
| Package identity is `Egoushka.X402.Mcp` version `0.1.0` (not published to NuGet) | `src/X402.Mcp/X402.Mcp.csproj` (`PackageId`, `Version`) | 2026-12-19 | `Egoushka.X402.Mcp`, `0.1.0` |
| Only the x402 `exact` payment scheme is implemented | `docs/explanation/payment-checks.md`, `docs/guide/how-it-works.md` | 2026-12-19 | Docs state "Only the `exact` scheme". No `upto` implementation. |
| A failed tool call is not settled (no charge on tool error) | `tests/X402.Mcp.Tests/PaidToolTests.cs` (`Failed_tool_is_not_charged`) | 2026-12-19 | Test asserts tool error, one verification, zero settlements. |

## Not measured

| Claim | What would measure it |
|---|---|
| `dotnet test` passes on a clean machine | Run `dotnet test` with .NET SDK 10.0.100+ and record exit code and summary. |
| End-to-end settlement on a real testnet | Run `samples/PaidMcpServer` + `samples/PayingAgent` against the public x402.org facilitator with a funded Base Sepolia test key; record the transaction hash. |
| Mainnet settlement | Run the same flow against a mainnet facilitator with real USDC; record tx hash and network. Not done. |
| Performance / latency overhead of the payment check | Benchmark a paid vs free tool call (same host, fixed iterations) and record p50/p99 and method. |
| Compatibility with specific MCP hosts as payers | Test `CallPaidToolAsync` against each named host; record host version and result. The library provides agent-side payment code, not host integration. |
