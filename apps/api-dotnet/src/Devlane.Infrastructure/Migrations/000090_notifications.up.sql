-- Oracle port of notifications (in-app inbox rows).
CREATE TABLE notifications (
    id VARCHAR2(36) PRIMARY KEY,
    title VARCHAR2(4000 CHAR) NOT NULL,
    message CLOB CHECK (message IS JSON),
    sender VARCHAR2(255) DEFAULT 'system',
    triggered_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    receiver_id VARCHAR2(36) NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    project_id VARCHAR2(36) REFERENCES projects (id) ON DELETE CASCADE,
    entity_identifier VARCHAR2(36),
    entity_name VARCHAR2(255),
    read_at TIMESTAMP,
    snoozed_till TIMESTAMP,
    archived_at TIMESTAMP,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL
)
/
CREATE INDEX notif_entity_identifier_idx ON notifications (entity_identifier)
/
CREATE INDEX notif_receiver_status_idx ON notifications (receiver_id, workspace_id, read_at, created_at)
