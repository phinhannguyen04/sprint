-- Oracle port of importers (with the progress columns from Go migration 000012) and exporters (history only).
CREATE TABLE importers (
    id VARCHAR2(36) PRIMARY KEY,
    service VARCHAR2(50) NOT NULL,
    status VARCHAR2(50) DEFAULT 'queued' NOT NULL,
    metadata CLOB CHECK (metadata IS JSON),
    config CLOB CHECK (config IS JSON),
    data CLOB CHECK (data IS JSON),
    imported_data CLOB CHECK (imported_data IS JSON),
    total_count NUMBER(10) DEFAULT 0 NOT NULL,
    processed_count NUMBER(10) DEFAULT 0 NOT NULL,
    error_count NUMBER(10) DEFAULT 0 NOT NULL,
    error_message CLOB,
    source_filename VARCHAR2(512 CHAR),
    project_id VARCHAR2(36) REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    initiated_by_id VARCHAR2(36) NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    token_id VARCHAR2(36) REFERENCES api_tokens (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL
)
/
CREATE INDEX idx_importers_project ON importers (project_id, created_at)
/
CREATE TABLE exporters (
    id VARCHAR2(36) PRIMARY KEY,
    name VARCHAR2(255 CHAR),
    type VARCHAR2(50) DEFAULT 'issue_exports' NOT NULL,
    provider VARCHAR2(50) NOT NULL,
    status VARCHAR2(50) DEFAULT 'queued' NOT NULL,
    reason CLOB,
    filters CLOB CHECK (filters IS JSON),
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    initiated_by_id VARCHAR2(36) NOT NULL REFERENCES users (id) ON DELETE CASCADE
)
/
CREATE INDEX idx_exporters_workspace ON exporters (workspace_id)
