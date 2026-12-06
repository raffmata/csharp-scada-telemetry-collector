using ScadaCollector.Core.Models;
using ScadaCollector.Core.Persistence;
using ScadaCollector.Core.Protocol;
using ScadaCollector.Core.Validation;

var validator = new StateChangeValidator(analogDeadband: 0.5);
var repository = new InMemoryTelemetryRepository();
var writer = new BatchTelemetryWriter(repository, batchSize: 10);

byte[] modbusRequest = ModbusFrameCodec.BuildReadHoldingRegistersRtu(unitId: 1, startAddress: 0x0100, registerCount: 4);
Console.WriteLine($"Modbus RTU poll frame ({modbusRequest.Length} bytes): {BitConverter.ToString(modbusRequest)}");

var now = DateTimeOffset.UtcNow;
var readings = new[]
{
    new DigitalStateReading("SUB-MOR-01", "REC-101.POS", DeviceEquipmentType.Recloser, SwitchState.Closed, now),
    new DigitalStateReading("SUB-MOR-01", "REC-101.POS", DeviceEquipmentType.Recloser, SwitchState.Closed, now.AddSeconds(1)),
    new DigitalStateReading("SUB-MOR-01", "SW-204.POS", DeviceEquipmentType.Breaker, SwitchState.FaultIndeterminate, now.AddSeconds(2)),
    new DigitalStateReading("SUB-MOR-01", "DIS-08.POS", DeviceEquipmentType.Disconnector, SwitchState.Open, now.AddSeconds(3))
};

int alarms = 0;
foreach (var reading in readings)
{
    var decision = validator.EvaluateDigital(reading);
    if (decision.AlarmTriggered)
    {
        alarms++;
        Console.WriteLine($"[ALARM] {reading.PointTag}: {decision.Reason}");
    }
    if (decision.Accepted && decision.Record is not null)
    {
        writer.Enqueue(decision.Record);
    }
}

var kvDecision = validator.EvaluateAnalog(new AnalogReading("SUB-MOR-01", "BUS-1.KV", 115.4, "kV", now.AddSeconds(4)));
if (kvDecision.Accepted && kvDecision.Record is not null)
{
    writer.Enqueue(kvDecision.Record);
}

int flushed = writer.Flush();
Console.WriteLine($"Flushed {flushed} validated telemetry records (alarms={alarms}, batches={repository.BatchWriteCount}).");
