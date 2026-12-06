using System.Text;
using ScadaCollector.Core.Models;
using ScadaCollector.Core.Persistence;
using ScadaCollector.Core.Protocol;
using ScadaCollector.Core.Validation;
using Xunit;

namespace ScadaCollector.Tests;

public class ScadaPipelineTests
{
    [Fact]
    public void ComputeCrc16_MatchesModbusStandardVector()
    {
        byte[] payload = Encoding.ASCII.GetBytes("123456789");
        ushort crc = ModbusFrameCodec.ComputeCrc16(payload);
        Assert.Equal((ushort)0x4B37, crc);
    }

    [Fact]
    public void ModbusRtuResponse_ValidatesAndRejectsCorruptedCrc()
    {
        byte[] body = { 0x01, 0x03, 0x04, 0x00, 0x7B, 0x01, 0xC8 };
        ushort crc = ModbusFrameCodec.ComputeCrc16(body);
        byte[] validFrame = new byte[body.Length + 2];
        Buffer.BlockCopy(body, 0, validFrame, 0, body.Length);
        validFrame[^2] = (byte)(crc & 0xFF);
        validFrame[^1] = (byte)((crc >> 8) & 0xFF);

        bool ok = ModbusFrameCodec.TryParseReadHoldingRegistersResponseRtu(
            validFrame,
            out byte unitId,
            out ushort[] registers);

        Assert.True(ok);
        Assert.Equal((byte)1, unitId);
        Assert.Equal(new ushort[] { 123, 456 }, registers);

        // Flip 1 bit -> must reject
        validFrame[4] ^= 0x10;
        bool corruptedOk = ModbusFrameCodec.TryParseReadHoldingRegistersResponseRtu(
            validFrame,
            out _,
            out _);
        Assert.False(corruptedOk);
    }

    [Fact]
    public void StateChangeValidator_FlagsInvalidStateAndSuppressesChatter()
    {
        var validator = new StateChangeValidator(
            analogDeadband: 0.5,
            chatterWindow: TimeSpan.FromSeconds(5),
            maxTransitionsInWindow: 3);

        var t0 = DateTimeOffset.UtcNow;

        // Indeterminate fault state triggers alarm
        var fault = validator.EvaluateDigital(
            new DigitalStateReading("SUB-01", "BRK-1", DeviceEquipmentType.Breaker, SwitchState.FaultIndeterminate, t0));
        Assert.True(fault.Accepted);
        Assert.True(fault.AlarmTriggered);
        Assert.Equal(PointQuality.InvalidState, fault.Record!.Quality);

        // Duplicate state is suppressed
        var first = validator.EvaluateDigital(
            new DigitalStateReading("SUB-01", "REC-1", DeviceEquipmentType.Recloser, SwitchState.Open, t0));
        var dup = validator.EvaluateDigital(
            new DigitalStateReading("SUB-01", "REC-1", DeviceEquipmentType.Recloser, SwitchState.Open, t0.AddSeconds(1)));
        Assert.True(first.Accepted);
        Assert.False(dup.Accepted);

        // Rapid bouncing exceeds threshold (transitions 2, 3, 4 within 5s)
        validator.EvaluateDigital(
            new DigitalStateReading("SUB-01", "REC-1", DeviceEquipmentType.Recloser, SwitchState.Closed, t0.AddSeconds(1)));
        validator.EvaluateDigital(
            new DigitalStateReading("SUB-01", "REC-1", DeviceEquipmentType.Recloser, SwitchState.Open, t0.AddSeconds(2)));
        var chatter = validator.EvaluateDigital(
            new DigitalStateReading("SUB-01", "REC-1", DeviceEquipmentType.Recloser, SwitchState.Closed, t0.AddSeconds(3)));
        Assert.True(chatter.AlarmTriggered);
        Assert.Equal(PointQuality.ChatterSuppressed, chatter.Record!.Quality);
    }

    [Fact]
    public void StateChangeValidator_FiltersAnalogNoiseInsideDeadband()
    {
        var validator = new StateChangeValidator(analogDeadband: 0.5);
        var now = DateTimeOffset.UtcNow;

        var r1 = validator.EvaluateAnalog(new AnalogReading("SUB-01", "KV-1", 115.0, "kV", now));
        var r2 = validator.EvaluateAnalog(new AnalogReading("SUB-01", "KV-1", 115.2, "kV", now.AddSeconds(1)));
        var r3 = validator.EvaluateAnalog(new AnalogReading("SUB-01", "KV-1", 115.8, "kV", now.AddSeconds(2)));

        Assert.True(r1.Accepted);
        Assert.False(r2.Accepted);
        Assert.True(r3.Accepted);
    }

    [Fact]
    public void BatchTelemetryWriter_AutoFlushesAndFormatsSqlStatements()
    {
        var repo = new InMemoryTelemetryRepository();
        var writer = new BatchTelemetryWriter(repo, batchSize: 2);
        var now = DateTimeOffset.UtcNow;

        writer.Enqueue(new ValidatedTelemetryRecord("SUB-01", "P1", "Recloser", 2, "Closed", PointQuality.Valid, now));
        Assert.Equal(1, writer.PendingCount);

        writer.Enqueue(new ValidatedTelemetryRecord("SUB-01", "P2", "Breaker", 1, "Open", PointQuality.Valid, now));
        Assert.Equal(0, writer.PendingCount);
        Assert.Equal(1, repo.BatchWriteCount);

        writer.Enqueue(new ValidatedTelemetryRecord("SUB-01", "KV-1", "kV", 115.4, "ANALOG", PointQuality.Valid, now));
        int flushed = writer.Flush();
        Assert.Equal(1, flushed);
        Assert.Equal(2, repo.BatchWriteCount);
        Assert.Equal(3, repo.PersistedRecords.Count);

        Assert.Contains("scada_telemetry_events", SqlDialectStatementBuilder.PostgreSqlInsertStatement);
        Assert.Contains("scada_telemetry_events", SqlDialectStatementBuilder.MySqlInsertStatement);
    }
}
