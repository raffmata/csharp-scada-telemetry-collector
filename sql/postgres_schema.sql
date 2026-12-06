-- PostgreSQL Schema for SCADA Telemetry Persistence & Alarm Audit

CREATE TABLE IF NOT EXISTS scada_telemetry_events (
    event_id         BIGSERIAL PRIMARY KEY,
    substation_id    VARCHAR(32) NOT NULL,
    point_tag        VARCHAR(64) NOT NULL,
    signal_type      VARCHAR(32) NOT NULL,
    numeric_value    DOUBLE PRECISION NOT NULL,
    state_label      VARCHAR(32) NOT NULL,
    quality_code     SMALLINT NOT NULL,
    recorded_at_utc  TIMESTAMPTZ NOT NULL,
    ingested_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_scada_substation_tag_time
    ON scada_telemetry_events (substation_id, point_tag, recorded_at_utc DESC);
