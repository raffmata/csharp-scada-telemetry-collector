using ScadaCollector.Core.Models;

namespace ScadaCollector.Core.Validation;

public sealed class ValidationDecision
{
    public bool Accepted { get; init; }
    public bool AlarmTriggered { get; init; }
    public string Reason { get; init; } = string.Empty;
    public ValidatedTelemetryRecord? Record { get; init; }
}

// Validates electrical grid equipment state transitions (switches, reclosers,
// disconnectors) and filters analog telemetry noise before database ingestion.
public sealed class StateChangeValidator
{
    private readonly double _analogDeadband;
    private readonly TimeSpan _chatterWindow;
    private readonly int _maxTransitionsInWindow;

    private readonly Dictionary<string, SwitchState> _lastSwitchStates = new();
    private readonly Dictionary<string, Queue<DateTimeOffset>> _transitionHistory = new();
    private readonly Dictionary<string, double> _lastAnalogValues = new();

    public StateChangeValidator(
        double analogDeadband = 0.25,
        TimeSpan? chatterWindow = null,
        int maxTransitionsInWindow = 3)
    {
        _analogDeadband = analogDeadband;
        _chatterWindow = chatterWindow ?? TimeSpan.FromSeconds(5);
        _maxTransitionsInWindow = maxTransitionsInWindow;
    }

    public ValidationDecision EvaluateDigital(DigitalStateReading reading)
    {
        string key = $"{reading.SubstationId}:{reading.PointTag}";

        if (reading.State == SwitchState.Intermediate || reading.State == SwitchState.FaultIndeterminate)
        {
            return new ValidationDecision
            {
                Accepted = true,
                AlarmTriggered = true,
                Reason = $"Invalid/indeterminate {reading.EquipmentType} state: {reading.State}",
                Record = new ValidatedTelemetryRecord(
                    reading.SubstationId,
                    reading.PointTag,
                    reading.EquipmentType.ToString(),
                    (double)reading.State,
                    reading.State.ToString(),
                    PointQuality.InvalidState,
                    reading.TimestampUtc)
            };
        }

        if (_lastSwitchStates.TryGetValue(key, out SwitchState prevState) && prevState == reading.State)
        {
            return new ValidationDecision
            {
                Accepted = false,
                AlarmTriggered = false,
                Reason = "Unchanged digital state suppressed"
            };
        }

        if (!_transitionHistory.TryGetValue(key, out Queue<DateTimeOffset>? history))
        {
            history = new Queue<DateTimeOffset>();
            _transitionHistory[key] = history;
        }

        while (history.Count > 0 && (reading.TimestampUtc - history.Peek()) > _chatterWindow)
        {
            history.Dequeue();
        }
        history.Enqueue(reading.TimestampUtc);

        _lastSwitchStates[key] = reading.State;

        if (history.Count > _maxTransitionsInWindow)
        {
            return new ValidationDecision
            {
                Accepted = true,
                AlarmTriggered = true,
                Reason = "Chatter threshold exceeded; contact bounce flagged",
                Record = new ValidatedTelemetryRecord(
                    reading.SubstationId,
                    reading.PointTag,
                    reading.EquipmentType.ToString(),
                    (double)reading.State,
                    reading.State.ToString(),
                    PointQuality.ChatterSuppressed,
                    reading.TimestampUtc)
            };
        }

        return new ValidationDecision
        {
            Accepted = true,
            AlarmTriggered = false,
            Reason = "Valid state transition",
            Record = new ValidatedTelemetryRecord(
                reading.SubstationId,
                reading.PointTag,
                reading.EquipmentType.ToString(),
                (double)reading.State,
                reading.State.ToString(),
                PointQuality.Valid,
                reading.TimestampUtc)
        };
    }

    public ValidationDecision EvaluateAnalog(AnalogReading reading)
    {
        string key = $"{reading.SubstationId}:{reading.PointTag}";
        if (_lastAnalogValues.TryGetValue(key, out double prevVal)
            && Math.Abs(reading.EngineeringValue - prevVal) < _analogDeadband)
        {
            return new ValidationDecision
            {
                Accepted = false,
                AlarmTriggered = false,
                Reason = "Inside analog deadband"
            };
        }

        _lastAnalogValues[key] = reading.EngineeringValue;
        return new ValidationDecision
        {
            Accepted = true,
            AlarmTriggered = false,
            Reason = "Analog delta accepted",
            Record = new ValidatedTelemetryRecord(
                reading.SubstationId,
                reading.PointTag,
                reading.Unit,
                reading.EngineeringValue,
                "ANALOG",
                PointQuality.Valid,
                reading.TimestampUtc)
        };
    }
}
