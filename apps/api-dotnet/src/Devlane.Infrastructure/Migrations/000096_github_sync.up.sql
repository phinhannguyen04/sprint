-- Oracle port of github_repositories, github_repository_syncs, github_issue_syncs, github_webhook_events.
-- github_issue_syncs drops the Go (repository_sync_id, issue_id) UNIQUE so one issue can link several PRs of the same repo.
-- github_comment_syncs is unused by Go and omitted.
CREATE TABLE github_repositories (
    id VARCHAR2(36) PRIMARY KEY,
    name VARCHAR2(500 CHAR) NOT NULL,
    url CLOB,
    config CLOB CHECK (config IS JSON),
    repository_id NUMBER(19) NOT NULL,
    owner VARCHAR2(500 CHAR) NOT NULL,
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL
)
/
CREATE INDEX idx_github_repos_project ON github_repositories (project_id)
/
CREATE TABLE github_repository_syncs (
    id VARCHAR2(36) PRIMARY KEY,
    repository_id VARCHAR2(36) NOT NULL REFERENCES github_repositories (id) ON DELETE CASCADE,
    credentials CLOB CHECK (credentials IS JSON),
    actor_id VARCHAR2(36) NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    workspace_integration_id VARCHAR2(36) NOT NULL REFERENCES workspace_integrations (id) ON DELETE CASCADE,
    label_id VARCHAR2(36) REFERENCES labels (id) ON DELETE SET NULL,
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    auto_link NUMBER(1) DEFAULT 1 NOT NULL,
    auto_close_on_merge NUMBER(1) DEFAULT 1 NOT NULL,
    in_progress_state_id VARCHAR2(36) REFERENCES states (id) ON DELETE SET NULL,
    done_state_id VARCHAR2(36) REFERENCES states (id) ON DELETE SET NULL,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    CONSTRAINT uq_github_repo_syncs UNIQUE (project_id, repository_id)
)
/
CREATE INDEX idx_github_repo_syncs_wi ON github_repository_syncs (workspace_integration_id)
/
CREATE TABLE github_issue_syncs (
    id VARCHAR2(36) PRIMARY KEY,
    repo_issue_id NUMBER(19) NOT NULL,
    github_issue_id NUMBER(19) NOT NULL,
    issue_url CLOB NOT NULL,
    issue_id VARCHAR2(36) NOT NULL REFERENCES issues (id) ON DELETE CASCADE,
    repository_sync_id VARCHAR2(36) NOT NULL REFERENCES github_repository_syncs (id) ON DELETE CASCADE,
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    kind VARCHAR2(30) DEFAULT 'pull_request' NOT NULL,
    state VARCHAR2(30) DEFAULT 'open' NOT NULL,
    title VARCHAR2(1024 CHAR),
    draft NUMBER(1) DEFAULT 0 NOT NULL,
    merged_at TIMESTAMP,
    closed_at TIMESTAMP,
    author_login VARCHAR2(255 CHAR),
    base_branch VARCHAR2(255 CHAR),
    head_branch VARCHAR2(255 CHAR),
    detection_source VARCHAR2(30),
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL
)
/
CREATE INDEX idx_github_issue_syncs_issue ON github_issue_syncs (issue_id)
/
CREATE INDEX idx_github_issue_syncs_repo_issue ON github_issue_syncs (repo_issue_id)
/
CREATE INDEX idx_github_issue_syncs_rsync ON github_issue_syncs (repository_sync_id)
/
CREATE TABLE github_webhook_events (
    id VARCHAR2(36) PRIMARY KEY,
    delivery_id VARCHAR2(255) NOT NULL,
    event VARCHAR2(64) NOT NULL,
    action VARCHAR2(64),
    installation_id NUMBER(19),
    workspace_integration_id VARCHAR2(36) REFERENCES workspace_integrations (id) ON DELETE SET NULL,
    repository_full_name VARCHAR2(500 CHAR),
    payload CLOB NOT NULL CHECK (payload IS JSON),
    status VARCHAR2(30) DEFAULT 'received' NOT NULL,
    error CLOB,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    processed_at TIMESTAMP,
    CONSTRAINT uq_github_webhook_delivery UNIQUE (delivery_id)
)
/
CREATE INDEX idx_github_webhook_events_inst ON github_webhook_events (installation_id)
