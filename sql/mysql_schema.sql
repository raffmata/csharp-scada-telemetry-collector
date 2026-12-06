-- MySQL 8.0 Schema for SCADA Telemetry Persistence & Alarm Audit

CREATE TABLE IF NOT EXISTS scada_telemetry_events (
    event_id         BIGINT AUTO_INCREMENT PRIMARY KEY,
    substation_id    VARCHAR(32) NOT NULL,
    point_tag        VARCHAR(64) NOT NULL,
    signal_type      VARCHAR(32) NOT NULL,
    numeric_value    DOUBLE NOT NULL,
    state_label      VARCHAR(32) NOT NULL,
    quality_code     TINYINT NOT NULL,
    recorded_at_utc  DATETIME(3) NOT NULL,
    ingested_at_utc  TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
    KEY idx_scada_substation_tag_time (substation_id, point_tag, recorded_at_utc)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
