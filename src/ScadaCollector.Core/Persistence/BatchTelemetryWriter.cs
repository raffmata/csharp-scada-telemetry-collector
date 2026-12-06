using ScadaCollector.Core.Models;

namespace ScadaCollector.Core.Persistence;

public interface ITelemetryRepository
{
    void InsertBatch(IReadOnlyList<ValidatedTelemetryRecord> records);
}

public static class SqlDialectStatementBuilder
{
    public static string PostgreSqlInsertStatement =>
        "INSERT INTO scada_telemetry_events (substation_id, point_tag, signal_type, numeric_value, state_label, quality_code, recorded_at_utc) " +
        "VALUES (@substation_id, @point_tag, @signal_type, @numeric_value, @state_label, @quality_code, @recorded_at_utc);";

    public static string MySqlInsertStatement =>
        "INSERT INTO scada_telemetry_events (substation_id, point_tag, signal_type, numeric_value, state_label, quality_code, recorded_at_utc) " +
        "VALUES (?, ?, ?, ?, ?, ?, ?);";
}

public sealed class InMemoryTelemetryRepository : ITelemetryRepository
{
    private readonly List<ValidatedTelemetryRecord> _persisted = new();
    private int _batchCount;

    public IReadOnlyList<ValidatedTelemetryRecord> PersistedRecords => _persisted;
    public int BatchWriteCount => _batchCount;

    public void InsertBatch(IReadOnlyList<ValidatedTelemetryRecord> records)
    {
        if (records.Count == 0)
        {
            return;
        }
        _persisted.AddRange(records);
        _batchCount++;
    }
}

public sealed class BatchTelemetryWriter
{
    private readonly ITelemetryRepository _repository;
    private readonly int _batchSize;
    private readonly List<ValidatedTelemetryRecord> _pending = new();

    public BatchTelemetryWriter(ITelemetryRepository repository, int batchSize = 50)
    {
        _repository = repository;
        _batchSize = batchSize > 0 ? batchSize : 1;
    }

    public int PendingCount => _pending.Count;

    public void Enqueue(ValidatedTelemetryRecord record)
    {
        _pending.Add(record);
        if (_pending.Count >= _batchSize)
        {
            Flush();
        }
    }

    public int Flush()
    {
        if (_pending.Count == 0)
        {
            return 0;
        }

        int count = _pending.Count;
        _repository.InsertBatch(_pending.ToArray());
        _pending.Clear();
        return count;
    }
}
