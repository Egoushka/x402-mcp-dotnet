using System.Globalization;
using Microsoft.Data.Sqlite;
using X402.Mcp;

namespace X402.Mcp.SetupPack;

/// <summary>Persists settlement metadata only: no prompts, tool arguments or payment payloads.</summary>
public sealed class ReceiptStore
{
    private readonly string _connectionString;
    private readonly TimeProvider _timeProvider;

    public string DatabasePath { get; }

    public ReceiptStore(string databasePath, TimeProvider? timeProvider = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        DatabasePath = Path.GetFullPath(databasePath);
        _timeProvider = timeProvider ?? TimeProvider.System;
        var directory = Path.GetDirectoryName(DatabasePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        _connectionString = new SqliteConnectionStringBuilder { DataSource = DatabasePath }.ToString();
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS receipts (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                recorded_at TEXT NOT NULL,
                tool TEXT NOT NULL,
                amount TEXT NOT NULL,
                asset TEXT NOT NULL,
                network TEXT NOT NULL,
                pay_to TEXT NOT NULL,
                success INTEGER NOT NULL,
                tx_hash TEXT NULL,
                payer TEXT NULL,
                error_reason TEXT NULL
            );
            """;
        command.ExecuteNonQuery();
    }

    public async ValueTask RecordAsync(X402SettlementRecord record, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO receipts (
                recorded_at, tool, amount, asset, network, pay_to, success, tx_hash, payer, error_reason)
            VALUES (
                $recorded_at, $tool, $amount, $asset, $network, $pay_to, $success, $tx_hash, $payer, $error_reason);
            """;
        command.Parameters.AddWithValue("$recorded_at", _timeProvider.GetUtcNow().ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$tool", record.Tool);
        command.Parameters.AddWithValue("$amount", record.Amount);
        command.Parameters.AddWithValue("$asset", record.Asset);
        command.Parameters.AddWithValue("$network", record.Network);
        command.Parameters.AddWithValue("$pay_to", record.PayTo);
        command.Parameters.AddWithValue("$success", record.Success ? 1 : 0);
        command.Parameters.AddWithValue("$tx_hash", (object?)record.Transaction ?? DBNull.Value);
        command.Parameters.AddWithValue("$payer", (object?)record.Payer ?? DBNull.Value);
        command.Parameters.AddWithValue("$error_reason", (object?)record.ErrorReason ?? DBNull.Value);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<StoredReceipt>> RecentAsync(int limit = 20, CancellationToken cancellationToken = default) // derive: default sample receipt page size, clamped to 1-100
    {
        limit = Math.Clamp(limit, 1, 100);
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT recorded_at, tool, amount, asset, network, pay_to, success, tx_hash, payer, error_reason
            FROM receipts
            ORDER BY id DESC
            LIMIT $limit;
            """;
        command.Parameters.AddWithValue("$limit", limit);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var receipts = new List<StoredReceipt>();
        while (await reader.ReadAsync(cancellationToken))
        {
            receipts.Add(new StoredReceipt(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5),
                reader.GetInt64(6) == 1,
                reader.IsDBNull(7) ? null : reader.GetString(7),
                reader.IsDBNull(8) ? null : reader.GetString(8),
                reader.IsDBNull(9) ? null : reader.GetString(9)));
        }

        return receipts;
    }
}

public sealed record StoredReceipt(
    string RecordedAt,
    string Tool,
    string Amount,
    string Asset,
    string Network,
    string PayTo,
    bool Success,
    string? Transaction,
    string? Payer,
    string? ErrorReason);
