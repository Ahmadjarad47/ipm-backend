using System.Text.Json;
using Npgsql;
using NpgsqlTypes;

namespace Ipm.OpenProjectImport;

/// <summary>A value written to a jsonb column.</summary>
internal sealed record Jsonb(string Text)
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public static Jsonb Of(object value) => new(JsonSerializer.Serialize(value, Web));
}

/// <summary>Plain parameterised inserts inside one transaction, counted per table for the report.</summary>
internal sealed class Writer(NpgsqlConnection db, NpgsqlTransaction tx)
{
    public SortedDictionary<string, int> Counts { get; } = new(StringComparer.Ordinal);

    public Task InsertAsync(string table, IReadOnlyList<(string Column, object? Value)> row, CancellationToken ct) => InsertAsync(table, row, ifMissing: false, ct);

    /// <summary>Inserts the row unless one with the same id (or unique key) is there already: phase 2 adds and never overwrites.</summary>
    public async Task<int> InsertAsync(string table, IReadOnlyList<(string Column, object? Value)> row, bool ifMissing, CancellationToken ct)
    {
        var columns = string.Join(", ", row.Select(c => c.Column));
        var values = string.Join(", ", row.Select((_, i) => $"@p{i}"));
        var conflict = ifMissing ? " on conflict do nothing" : string.Empty;
        await using var command = new NpgsqlCommand($"insert into {table} ({columns}) values ({values}){conflict}", db, tx);
        for (var i = 0; i < row.Count; i++)
        {
            command.Parameters.Add(Parameter($"p{i}", row[i].Value));
        }

        var inserted = await command.ExecuteNonQueryAsync(ct);
        Counts[table] = Counts.GetValueOrDefault(table) + inserted;
        return inserted;
    }

    public async Task ExecuteAsync(string sql, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(sql, db, tx);
        command.CommandTimeout = 300;
        await command.ExecuteNonQueryAsync(ct);
    }

    /// <summary>A statement with parameters (updates of phase 2), counted under <paramref name="label"/>.</summary>
    public async Task<int> ExecuteAsync(string label, string sql, IReadOnlyList<object?> parameters, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(sql, db, tx);
        for (var i = 0; i < parameters.Count; i++)
        {
            command.Parameters.Add(Parameter($"p{i}", parameters[i]));
        }

        var changed = await command.ExecuteNonQueryAsync(ct);
        Counts[label] = Counts.GetValueOrDefault(label) + changed;
        return changed;
    }

    public async Task<List<T>> QueryAsync<T>(string sql, Func<NpgsqlDataReader, T> row, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(sql, db, tx);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var result = new List<T>();
        while (await reader.ReadAsync(ct))
        {
            result.Add(row(reader));
        }

        return result;
    }

    private static NpgsqlParameter Parameter(string name, object? value) => value switch
    {
        null => new NpgsqlParameter(name, DBNull.Value),
        Jsonb json => new NpgsqlParameter(name, NpgsqlDbType.Jsonb) { Value = json.Text },
        Guid[] ids => new NpgsqlParameter(name, NpgsqlDbType.Array | NpgsqlDbType.Uuid) { Value = ids },
        string[] texts => new NpgsqlParameter(name, NpgsqlDbType.Array | NpgsqlDbType.Text) { Value = texts },
        DateOnly date => new NpgsqlParameter(name, NpgsqlDbType.Date) { Value = date },
        DateTimeOffset at => new NpgsqlParameter(name, NpgsqlDbType.TimestampTz) { Value = at.ToUniversalTime() },
        _ => new NpgsqlParameter(name, value),
    };
}
