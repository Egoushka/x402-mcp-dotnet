using x402;
using X402.Mcp;
using X402.Mcp.SetupPack;

var builder = WebApplication.CreateBuilder(args);

var payTo = builder.Configuration["X402:PayTo"]?.Trim();
if (string.IsNullOrWhiteSpace(payTo))
{
    throw new InvalidOperationException("Set X402:PayTo (or env X402__PayTo) to the address that receives payments.");
}

var facilitatorUrl = builder.Configuration["X402:FacilitatorUrl"] ?? "https://x402.org/facilitator/";
if (!Uri.TryCreate(facilitatorUrl, UriKind.Absolute, out var facilitatorUri) || facilitatorUri.Scheme != Uri.UriSchemeHttps)
{
    throw new InvalidOperationException("Set X402:FacilitatorUrl to an absolute https facilitator URL.");
}

var packPath = builder.Configuration["X402:PackPath"]
    ?? Path.Combine(AppContext.BaseDirectory, "packs", SetupPackCatalog.FileName);
var receiptsPath = builder.Configuration["X402:ReceiptsPath"] ?? Path.Combine("data", "receipts.db");

var catalog = SetupPackCatalog.Load(packPath);
builder.Services.AddSingleton(catalog);
builder.Services.AddSingleton(new ReceiptStore(receiptsPath));
builder.Services.WithHttpFacilitator(facilitatorUrl); // trailing slash: HttpClient drops the last segment without it
builder.Services.AddMcpServer()
    .WithHttpTransport()
    .WithTools<SetupPackTools>()
    .WithX402Payments(o =>
    {
        // Base Sepolia testnet only; this sample does not expose a mainnet switch.
        o.PayTo = payTo;
        o.Asset = X402McpOptions.BaseSepoliaUsdc;
        o.Network = "eip155:84532";
    });
builder.Services.AddOptions<X402McpOptions>().Configure<ReceiptStore>((options, receipts) =>
{
    options.OnSettlement = receipts.RecordAsync;
});

var app = builder.Build();
app.MapGet("/", () => Results.Text(
    "x402 MCP setup pack server. Free tools: pack_list, pack_search. Paid tool: pack_compose. MCP endpoint: /mcp\n",
    "text/plain"));
app.MapGet("/healthz", () => Results.Ok(new
{
    ok = true,
    pack = catalog.Id,
    catalog.Version,
    slices = catalog.Slices.Count,
}));
app.MapMcp("/mcp");
app.Run();
