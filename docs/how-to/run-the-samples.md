# Run the samples against the testnet

The server sample needs an address to receive payments:

```bash
dotnet run --project samples/PaidMcpServer --urls http://localhost:5000 --X402:PayTo=0xYourAddress
```

The agent sample needs a Base Sepolia test key in `X402_PRIVATE_KEY`:

```bash
X402_PRIVATE_KEY=<base sepolia test key> dotnet run --project samples/PayingAgent -- http://localhost:5000/mcp USD
```

Fund the test key with Base Sepolia USDC from [faucet.circle.com](https://faucet.circle.com). An empty wallet gets
`Payment refused: invalid_exact_evm_insufficient_balance` from the facilitator, which also shows the signed payload
was accepted as well-formed.

The facilitator defaults to `https://x402.org/facilitator/`; override it with `--X402:FacilitatorUrl=...` and keep
the trailing slash.

## Setup pack sample

The setup pack server exposes free `pack_list` and `pack_search` tools and paid `pack_compose` on Base Sepolia:

```bash
X402__PayTo=0xYourAddress dotnet run --project samples/SetupPackServer
# In another shell, with a funded Base Sepolia test key:
X402_PRIVATE_KEY=<base sepolia test key> dotnet run --project samples/SetupPackAgent -- http://localhost:5000/mcp dotnet-server
```

The agent calls `pack_compose` with `slice=dotnet-server`, prints the paid slice and a `sepolia.basescan.org` transaction URL, and never prints the private key. `X402__ReceiptsPath` overrides the SQLite receipt path (`data/receipts.db` by default, which is gitignored). The server pins Base Sepolia USDC and accepts only an absolute https facilitator URL; keep `X402__FacilitatorUrl` on a testnet facilitator.
