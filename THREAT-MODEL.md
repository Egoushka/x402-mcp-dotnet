# Threat model

Last reviewed: 2026-12-21. Scope: the `X402.Mcp` library (`OnSettlement` hook and paid tool path), the free setup pack in `packs/`, and `samples/SetupPackServer`.

## What we are working on

A .NET library that charges per MCP tool call with x402 `exact` payments, plus a sample server exposing free `pack_list`/`pack_search` tools and one paid `pack_compose` tool (`1000` atomic USDC on Base Sepolia, `eip155:84532`). The sample stores settlement metadata in local SQLite through `X402McpOptions.OnSettlement`; it stores no prompts, tool arguments or payment payloads.

Assets: payer funds (Base Sepolia test USDC only), the server's receiving address and facilitator configuration, settlement records, and the paid pack body.

## What can go wrong

- **Payment replay or price/recipient substitution.** A client could reuse a signed authorization, pay another tool's resource, or alter price, asset, recipient or network.
- **Output released before settlement.** The tool runs before settlement completes; a failed settlement must not leak the tool output and the client must not be charged twice.
- **Receipt data leak.** A settlement hook could receive tool arguments, prompts, private keys or the signed payment payload and persist them.
- **Receipt hook failure.** A failing database or callback could hide a successful paid result or make an unpaid call succeed.
- **Facilitator URL / SSRF.** The server sends verification and settlement requests to a configured facilitator URL.
- **Public exposure of the sample.** The sample adds no auth, rate limiting or TLS termination; exposing it directly would allow anonymous free tool calls and paid-call spam.
- **Mainnet loss.** A misconfigured server could ask payers to sign mainnet USDC instead of test USDC.
- **Input abuse.** Free search input or a malformed pack file could cause errors or excessive work.

## What we do about it

- The server builds the price, asset, network and `PayTo` from server configuration and `[PaidTool]` metadata, not from the client. The processor checks the payload resource, version, scheme, network, amount, asset, `PayTo`, `to`, value and validity window before calling the facilitator, then asks the facilitator to verify and settle. Only the server-configured requirement can be settled.
- The tool result is withheld until settlement succeeds; a declined settlement or facilitator exception returns a settlement error and records failure metadata. A failed tool call is never settled.
- `OnSettlement` receives `X402SettlementRecord` metadata only: tool name, price, asset, network, `PayTo`, success flag, transaction hash/payer when settled, and a failure label/error on failure. Hook exceptions are logged and do not alter the tool result or settlement response.
- The sample defaults to Base Sepolia and documents testnet-only use; `samples/SetupPackServer` rejects blank `PayTo`, pins Base Sepolia USDC/network and requires an absolute https facilitator URL. No mainnet configuration or private keys are added to the server. Private keys stay in the paying agent's environment/config, never in server code or output.
- The sample's facilitator URL is server operator configuration, defaulting to the public `https://x402.org/facilitator/`, not a URL taken from a caller. Before any hosted deployment, the platform edge must add authentication, rate limiting and endpoint policy.
- Pack search bounds query length and word count and caps results; the sample pack is loaded and validated at startup.

## Known limits and accepted risks

- This sample server is not a hosted public service. Its receipt SQLite store and free tools are for local/testnet use until a platform deployment adds auth, rate limiting, audit and monitoring.
- Duplicate signed payments can execute the tool more than once, but only one settlement can succeed and output is only released on successful settlement (documented in `docs/claims.md`).
- Base Sepolia only, per the security ledger; any mainnet use needs an explicit owner decision and a separate audit.
- A full security audit is required before a public paid endpoint or launch.
