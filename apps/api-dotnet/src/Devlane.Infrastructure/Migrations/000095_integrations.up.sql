-- Oracle port of integrations + workspace_integrations (with the GitHub App columns from Go migration 000003).
CREATE TABLE integrations (
    id VARCHAR2(36) PRIMARY KEY,
    title VARCHAR2(400 CHAR) NOT NULL,
    provider VARCHAR2(400 CHAR) NOT NULL,
    network NUMBER(10) DEFAULT 1 NOT NULL,
    description CLOB CHECK (description IS JSON),
    author VARCHAR2(400 CHAR),
    webhook_url CLOB,
    webhook_secret CLOB,
    redirect_url CLOB,
    metadata CLOB CHECK (metadata IS JSON),
    verified NUMBER(1) DEFAULT 0 NOT NULL,
    avatar_url CLOB,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    CONSTRAINT uq_integrations_provider UNIQUE (provider)
)
/
CREATE TABLE workspace_integrations (
    id VARCHAR2(36) PRIMARY KEY,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    actor_id VARCHAR2(36) NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    integration_id VARCHAR2(36) NOT NULL REFERENCES integrations (id) ON DELETE CASCADE,
    api_token_id VARCHAR2(36) REFERENCES api_tokens (id) ON DELETE CASCADE,
    metadata CLOB CHECK (metadata IS JSON),
    config CLOB CHECK (config IS JSON),
    installation_id NUMBER(19),
    account_login VARCHAR2(255 CHAR),
    account_type VARCHAR2(50 CHAR),
    account_avatar_url CLOB,
    suspended_at TIMESTAMP,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    CONSTRAINT uq_workspace_integrations UNIQUE (workspace_id, integration_id)
)
/
CREATE INDEX idx_workspace_integrations_ws ON workspace_integrations (workspace_id)
/
CREATE UNIQUE INDEX idx_workspace_integrations_inst ON workspace_integrations (
    CASE WHEN installation_id IS NOT NULL AND deleted_at IS NULL THEN installation_id END)
/
INSERT INTO integrations (id, title, provider, network, description, author, verified, avatar_url)
VALUES ('6f1d2c3a-0001-4a5b-8c9d-0e1f2a3b4c01', 'GitHub', 'github', 1,
        '{"text":"Two-way sync between GitHub pull requests and Devlane issues."}', 'Devlane', 1,
        'https://github.githubassets.com/images/modules/logos_page/GitHub-Mark.png')
/
INSERT INTO integrations (id, title, provider, network, verified)
VALUES ('6f1d2c3a-0002-4a5b-8c9d-0e1f2a3b4c02', 'Slack', 'slack', 1, 1)
