namespace ScadaCollector.Core.Models;

public enum DeviceEquipmentType
{
    Breaker,
    Recloser,
    Disconnector,
    VoltageSensor
}

public enum SwitchState
{
    Intermediate = 0,
    Open = 1,
    Closed = 2,
    FaultIndeterminate = 3
}

public enum PointQuality
{
    Valid = 0,
    ChatterSuppressed = 1,
    InvalidState = 2,
    CommTimeout = 3
}

public sealed record DigitalStateReading(
    string SubstationId,
    string PointTag,
    DeviceEquipmentType EquipmentType,
    SwitchState State,
    DateTimeOffset TimestampUtc);

public sealed record AnalogReading(
    string SubstationId,
    string PointTag,
    double EngineeringValue,
    string Unit,
    DateTimeOffset TimestampUtc);

public sealed record ValidatedTelemetryRecord(
    string SubstationId,
    string PointTag,
    string SignalType,
    double NumericValue,
    string StateLabel,
    PointQuality Quality,
    DateTimeOffset TimestampUtc);
