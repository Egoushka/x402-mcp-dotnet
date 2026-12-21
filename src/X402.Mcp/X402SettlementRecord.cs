namespace X402.Mcp;

/// <summary>
/// Metadata for one settlement attempt, passed to <see cref="X402McpOptions.OnSettlement"/>.
/// It never contains tool arguments, prompts or the signed payment payload.
/// </summary>
/// <param name="Tool">MCP tool name.</param>
/// <param name="Amount">Price in atomic units of the asset.</param>
/// <param name="Asset">Token contract address.</param>
/// <param name="Network">CAIP-2 network id.</param>
/// <param name="PayTo">Receiving address the payment was checked against.</param>
/// <param name="Success">Whether the facilitator settled the payment.</param>
/// <param name="Transaction">Settlement transaction hash when <paramref name="Success"/> is true.</param>
/// <param name="Payer">Payer address reported by the facilitator when <paramref name="Success"/> is true.</param>
/// <param name="ErrorReason">Facilitator error or a short settlement failure label when <paramref name="Success"/> is false.</param>
public sealed record X402SettlementRecord(
    string Tool,
    string Amount,
    string Asset,
    string Network,
    string PayTo,
    bool Success,
    string? Transaction = null,
    string? Payer = null,
    string? ErrorReason = null);
