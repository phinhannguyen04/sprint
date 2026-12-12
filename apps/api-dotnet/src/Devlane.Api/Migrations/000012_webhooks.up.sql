-- WorkspaceExtras: outbound workspace webhooks and their delivery logs.
CREATE TABLE webhooks (
    id VARCHAR2(36) PRIMARY KEY,
    url VARCHAR2(1024) NOT NULL,
    secret_key VARCHAR2(255),
    is_active NUMBER(1) DEFAULT 1 NOT NULL,
    project NUMBER(1) DEFAULT 0 NOT NULL,
    issue NUMBER(1) DEFAULT 0 NOT NULL,
    module NUMBER(1) DEFAULT 0 NOT NULL,
    cycle NUMBER(1) DEFAULT 0 NOT NULL,
    issue_comment NUMBER(1) DEFAULT 0 NOT NULL,
    is_internal NUMBER(1) DEFAULT 0 NOT NULL,
    version VARCHAR2(50) DEFAULT 'v1' NOT NULL,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL
)
/
CREATE INDEX idx_webhooks_workspace ON webhooks (workspace_id)
/
CREATE TABLE webhook_logs (
    id VARCHAR2(36) PRIMARY KEY,
    webhook_id VARCHAR2(36) NOT NULL,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    event_type VARCHAR2(255),
    request_method VARCHAR2(10),
    request_headers CLOB,
    request_body CLOB,
    response_status CLOB,
    response_headers CLOB,
    response_body CLOB,
    retry_count NUMBER(5) DEFAULT 0 NOT NULL,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL
)
/
CREATE INDEX idx_webhook_logs_webhook ON webhook_logs (webhook_id, created_at)
