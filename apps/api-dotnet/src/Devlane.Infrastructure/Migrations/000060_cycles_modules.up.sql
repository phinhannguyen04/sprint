-- Oracle port of cycles, cycle_issues, modules, module_members, module_issues, module_links.
CREATE TABLE cycles (
    id VARCHAR2(36) PRIMARY KEY,
    name VARCHAR2(255 CHAR) NOT NULL,
    description CLOB,
    start_date TIMESTAMP,
    end_date TIMESTAMP,
    status VARCHAR2(255 CHAR) DEFAULT 'draft',
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    owned_by_id VARCHAR2(36) NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    sort_order BINARY_DOUBLE DEFAULT 65535 NOT NULL,
    progress_snapshot CLOB CHECK (progress_snapshot IS JSON),
    archived_at TIMESTAMP,
    timezone VARCHAR2(255) DEFAULT 'UTC' NOT NULL,
    version NUMBER(10) DEFAULT 1 NOT NULL
)
/
CREATE INDEX idx_cycles_project ON cycles (project_id)
/
CREATE INDEX idx_cycles_workspace ON cycles (workspace_id)
/
CREATE TABLE cycle_issues (
    id VARCHAR2(36) PRIMARY KEY,
    cycle_id VARCHAR2(36) NOT NULL REFERENCES cycles (id) ON DELETE CASCADE,
    issue_id VARCHAR2(36) NOT NULL REFERENCES issues (id) ON DELETE CASCADE,
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    CONSTRAINT uq_cycle_issues UNIQUE (cycle_id, issue_id)
)
/
CREATE INDEX idx_cycle_issues_cycle ON cycle_issues (cycle_id)
/
CREATE INDEX idx_cycle_issues_issue ON cycle_issues (issue_id)
/
CREATE TABLE modules (
    id VARCHAR2(36) PRIMARY KEY,
    name VARCHAR2(255 CHAR) NOT NULL,
    description CLOB,
    start_date DATE,
    target_date DATE,
    status VARCHAR2(50 CHAR) DEFAULT 'backlog' NOT NULL,
    sort_order BINARY_DOUBLE DEFAULT 65535 NOT NULL,
    lead_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL
)
/
CREATE INDEX idx_modules_project ON modules (project_id)
/
CREATE TABLE module_members (
    id VARCHAR2(36) PRIMARY KEY,
    module_id VARCHAR2(36) NOT NULL REFERENCES modules (id) ON DELETE CASCADE,
    member_id VARCHAR2(36) NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    CONSTRAINT uq_module_members UNIQUE (module_id, member_id)
)
/
CREATE TABLE module_issues (
    id VARCHAR2(36) PRIMARY KEY,
    module_id VARCHAR2(36) NOT NULL REFERENCES modules (id) ON DELETE CASCADE,
    issue_id VARCHAR2(36) NOT NULL REFERENCES issues (id) ON DELETE CASCADE,
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    CONSTRAINT uq_module_issues UNIQUE (module_id, issue_id)
)
/
CREATE INDEX idx_module_issues_module ON module_issues (module_id)
/
CREATE INDEX idx_module_issues_issue ON module_issues (issue_id)
/
CREATE TABLE module_links (
    id VARCHAR2(36) PRIMARY KEY,
    title VARCHAR2(255 CHAR) NOT NULL,
    url CLOB NOT NULL,
    module_id VARCHAR2(36) NOT NULL REFERENCES modules (id) ON DELETE CASCADE,
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL
)
/
CREATE INDEX idx_module_links_module ON module_links (module_id)
