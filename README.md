# Industrial SCADA & Modbus Telemetry Collector (C# / .NET 8)

A cross-platform (**Linux & Windows**) C# .NET 8 telemetry validation and ingestion module engineered for electric-grid SCADA environments: Modbus RTU/TCP binary frame encoding & CRC-16 verification, breaker/recloser state validation, chatter suppression, analog deadband filtering, and batch persistence for PostgreSQL and MySQL.

## Architecture Overview

![Architecture](docs/architecture.svg)

### Key Engineering Highlights
* **Modbus RTU/TCP Codec (`Protocol/ModbusFrameCodec.cs`):** Builds Modbus TCP MBAP & RTU frames (`0x03` Read Holding Registers) and validates incoming payloads with standard `CRC-16/MODBUS` verification.
* **Substation Equipment State Validator (`Validation/StateChangeValidator.cs`):**
  * Flags `Intermediate` and `FaultIndeterminate` equipment states as operational alarms (`PointQuality.InvalidState`).
  * Suppresses unchanged digital polls and detects rapid contact bounce (`PointQuality.ChatterSuppressed`).
  * Filters analog noise inside configurable engineering deadbands.
* **Batch SQL Persistence (`Persistence/BatchTelemetryWriter.cs` & `sql/`):** Buffers validated events into configurable batches and ships schemas/parameterized queries for both **PostgreSQL** and **MySQL 8.0**.
* **Cross-Platform xUnit Suite & CI (`.github/workflows/ci.yml`):** Automated restore, build, test, and CLI simulation on both `ubuntu-latest` and `windows-latest`.

## Build & Test

```bash
dotnet restore ScadaTelemetry.sln
dotnet build ScadaTelemetry.sln --configuration Release --no-restore
dotnet test ScadaTelemetry.sln --configuration Release --no-build
dotnet run --project src/ScadaCollector.Cli/ScadaCollector.Cli.csproj --configuration Release --no-build
```
