-- Oracle port of slack_channel_links. channel_id/channel_name are nullable because '' is NULL in Oracle (Go allowed '').
CREATE TABLE slack_channel_links (
    id VARCHAR2(36) PRIMARY KEY,
    workspace_integration_id VARCHAR2(36) NOT NULL REFERENCES workspace_integrations (id) ON DELETE CASCADE,
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    channel_id VARCHAR2(64),
    channel_name VARCHAR2(255 CHAR),
    events CLOB DEFAULT '{}' NOT NULL CHECK (events IS JSON),
    actor_id VARCHAR2(36) NOT NULL,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36),
    updated_by_id VARCHAR2(36),
    CONSTRAINT uq_slack_links_project UNIQUE (project_id, deleted_at)
)
/
CREATE INDEX idx_slack_links_wi ON slack_channel_links (workspace_integration_id)
