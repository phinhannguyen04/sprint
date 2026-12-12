-- WorkspaceExtras: api_tokens (user tokens and workspace-scoped service tokens; token column is the sha256 hex hash).
CREATE TABLE api_tokens (
    id VARCHAR2(36) PRIMARY KEY,
    label VARCHAR2(255) NOT NULL,
    description CLOB,
    is_active NUMBER(1) DEFAULT 1 NOT NULL,
    last_used TIMESTAMP,
    token VARCHAR2(255) NOT NULL,
    user_id VARCHAR2(36) NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    user_type NUMBER(5) DEFAULT 0 NOT NULL,
    workspace_id VARCHAR2(36) REFERENCES workspaces (id) ON DELETE CASCADE,
    expired_at TIMESTAMP,
    is_service NUMBER(1) DEFAULT 0 NOT NULL,
    allowed_rate_limit VARCHAR2(255) DEFAULT '60/min' NOT NULL,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    CONSTRAINT uq_api_tokens_token UNIQUE (token)
)
/
CREATE INDEX idx_api_tokens_user ON api_tokens (user_id)
/
CREATE INDEX idx_api_tokens_workspace ON api_tokens (workspace_id)
