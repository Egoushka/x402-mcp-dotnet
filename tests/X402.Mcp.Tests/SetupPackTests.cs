using System.IO.Pipelines;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using x402.Client.EVM;
using x402.Facilitator;
using X402.Mcp.Client;
using X402.Mcp.SetupPack;

namespace X402.Mcp.Tests;

public sealed class SetupPackTests : IAsyncLifetime
{
    private const string BaseSepolia = "eip155:84532";
    private readonly SetupPackServerFixture _server = new();
    private readonly EVMWallet _wallet = new(Convert.ToHexString(RandomNumberGenerator.GetBytes(32)), BaseSepolia, 84532) { IgnoreAllowances = true };
    private McpClient _client = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => _client = await _server.ConnectAsync();

    public async ValueTask DisposeAsync()
    {
        await _client.DisposeAsync();
        await _server.DisposeAsync();
    }

    [Fact]
    public async Task Free_tools_list_and_search_without_payment()
    {
        var listed = await _client.CallToolAsync("pack_list", cancellationToken: Ct);
        Assert.NotEqual(true, listed.IsError);
        using var listJson = JsonDocument.Parse(Assert.IsType<TextContentBlock>(Assert.Single(listed.Content)).Text);
        Assert.Equal("x402-mcp-setup", listJson.RootElement.GetProperty("pack").GetString());
        var slices = listJson.RootElement.GetProperty("slices").EnumerateArray().Select(x => x.GetProperty("id").GetString()).ToList();
        Assert.Contains("dotnet-server", slices);
        Assert.Contains("agent-payment", slices);
        Assert.Contains("known-limits", slices);

        var found = await _client.CallToolAsync("pack_search", new Dictionary<string, object?> { ["query"] = "settlement limits" }, cancellationToken: Ct);
        Assert.NotEqual(true, found.IsError);
        using var searchJson = JsonDocument.Parse(Assert.IsType<TextContentBlock>(Assert.Single(found.Content)).Text);
        var match = Assert.Single(searchJson.RootElement.GetProperty("matches").EnumerateArray());
        Assert.Equal("known-limits", match.GetProperty("id").GetString());
        Assert.False(match.TryGetProperty("body", out _));
        Assert.Empty(_server.Facilitator.Verified);
    }

    [Fact]
    public async Task Paid_compose_without_payment_returns_payment_required()
    {
        var result = await _client.CallToolAsync("pack_compose", new Dictionary<string, object?> { ["slice"] = "dotnet-server" }, cancellationToken: Ct);

        Assert.True(result.IsError);
        var demand = result.GetPaymentRequired();
        Assert.NotNull(demand);
        Assert.Equal("mcp://tool/pack_compose", demand.Resource.Url);
        var requirement = Assert.Single(demand.Accepts);
        Assert.Equal("exact", requirement.Scheme.ToString().ToLowerInvariant());
        Assert.Equal(BaseSepolia, requirement.Network);
        Assert.Equal("1000", requirement.Amount);
        Assert.Equal(X402McpOptions.BaseSepoliaUsdc, requirement.Asset);
        Assert.Equal(SetupPackServerFixture.PayTo, requirement.PayTo);
        Assert.DoesNotContain("WithX402Payments", result.Content.OfType<TextContentBlock>().Select(c => c.Text));
        Assert.Empty(_server.Facilitator.Verified);
        Assert.Empty(_server.Settlements);
    }

    [Fact]
    public async Task Paying_client_gets_pack_slice_and_settlement_record()
    {
        var result = await _client.CallPaidToolAsync(
            "pack_compose",
            new Dictionary<string, object?> { ["slice"] = "dotnet-server" },
            _wallet,
            Ct);

        Assert.NotEqual(true, result.IsError);
        using var doc = JsonDocument.Parse(Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
        Assert.Equal("2026-12-21", doc.RootElement.GetProperty("version").GetString());
        Assert.Equal("dotnet-server", doc.RootElement.GetProperty("slice").GetProperty("id").GetString());
        Assert.Contains("WithX402Payments", doc.RootElement.GetProperty("slice").GetProperty("body").GetString());
        Assert.NotEmpty(doc.RootElement.GetProperty("slice").GetProperty("sources").EnumerateArray());

        var settlement = result.GetPaymentSettlement();
        Assert.NotNull(settlement);
        Assert.Equal("0xfeedface", settlement.Transaction);
        var receipt = Assert.Single(_server.Settlements);
        Assert.Equal("pack_compose", receipt.Tool);
        Assert.Equal("1000", receipt.Amount);
        Assert.Equal(BaseSepolia, receipt.Network);
        Assert.True(receipt.Success);
        Assert.Equal("0xfeedface", receipt.Transaction);
    }

    [Fact]
    public async Task Unknown_slice_is_not_charged()
    {
        var result = await _client.CallPaidToolAsync(
            "pack_compose",
            new Dictionary<string, object?> { ["slice"] = "not-a-slice" },
            _wallet,
            Ct);

        Assert.True(result.IsError);
        Assert.Null(result.GetPaymentRequired());
        Assert.Single(_server.Facilitator.Verified);
        Assert.Empty(_server.Facilitator.Settled);
        Assert.Empty(_server.Settlements);
    }

    [Fact]
    public async Task Receipt_store_records_only_settlement_metadata()
    {
        var directory = Path.Combine(Path.GetTempPath(), "x402-receipts-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new ReceiptStore(Path.Combine(directory, "receipts.db"));
            await store.RecordAsync(new X402SettlementRecord(
                "pack_compose", "1000", X402McpOptions.BaseSepoliaUsdc, BaseSepolia,
                SetupPackServerFixture.PayTo, true, "0xabc", "0xpayer"), Ct);
            await store.RecordAsync(new X402SettlementRecord(
                "pack_compose", "1000", X402McpOptions.BaseSepoliaUsdc, BaseSepolia,
                SetupPackServerFixture.PayTo, false, ErrorReason: "insufficient_funds"), Ct);

            var rows = await store.RecentAsync(cancellationToken: Ct);
            Assert.Equal(2, rows.Count);
            Assert.False(rows[0].Success);
            Assert.Equal("insufficient_funds", rows[0].ErrorReason);
            Assert.True(rows[1].Success);
            Assert.Equal("0xabc", rows[1].Transaction);
            Assert.Equal("0xpayer", rows[1].Payer);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}

public sealed class SetupPackServerFixture : IAsyncDisposable
{
    public const string PayTo = McpServerFixture.PayTo;

    private readonly Pipe _clientToServer = new();
    private readonly Pipe _serverToClient = new();
    private readonly CancellationTokenSource _cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
    private readonly ServiceProvider _services;
    private readonly Task _serverTask;

    public FakeFacilitator Facilitator { get; } = new();
    public List<X402SettlementRecord> Settlements { get; } = [];

    public SetupPackServerFixture()
    {
        var packPath = Path.Combine(AppContext.BaseDirectory, "packs", SetupPackCatalog.FileName);
        var catalog = SetupPackCatalog.Load(packPath);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IFacilitatorV2Client>(Facilitator);
        services.AddSingleton(catalog);
        services.AddMcpServer()
            .WithStreamServerTransport(_clientToServer.Reader.AsStream(), _serverToClient.Writer.AsStream())
            .WithTools<SetupPackTools>()
            .WithX402Payments(o =>
            {
                o.PayTo = PayTo;
                o.OnSettlement = (record, _) =>
                {
                    Settlements.Add(record);
                    return ValueTask.CompletedTask;
                };
            });

        _services = services.BuildServiceProvider(validateScopes: true);
        _serverTask = _services.GetRequiredService<McpServer>().RunAsync(_cts.Token);
    }

    public Task<McpClient> ConnectAsync() =>
        McpClient.CreateAsync(
            new StreamClientTransport(_clientToServer.Writer.AsStream(), _serverToClient.Reader.AsStream()),
            new McpClientOptions { DiscoverProbeTimeout = TimeSpan.FromSeconds(30) },
            cancellationToken: TestContext.Current.CancellationToken);

    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync();
        _clientToServer.Writer.Complete();
        _serverToClient.Writer.Complete();
        await _serverTask;
        await _services.DisposeAsync();
        _cts.Dispose();
    }
}
