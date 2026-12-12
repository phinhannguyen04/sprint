-- Oracle port of issues, issue_assignees, issue_labels.
-- type_id / estimate_point_id intentionally have no FK (issue_types / estimate_points belong to other features).
CREATE TABLE issues (
    id VARCHAR2(36) PRIMARY KEY,
    name VARCHAR2(255 CHAR) NOT NULL,
    description CLOB CHECK (description IS JSON),
    priority VARCHAR2(30),
    start_date DATE,
    target_date DATE,
    sequence_id NUMBER(10) DEFAULT 1 NOT NULL,
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    state_id VARCHAR2(36) REFERENCES states (id) ON DELETE SET NULL,
    parent_id VARCHAR2(36) REFERENCES issues (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    sort_order BINARY_DOUBLE DEFAULT 65535 NOT NULL,
    completed_at TIMESTAMP,
    archived_at TIMESTAMP,
    is_draft NUMBER(1) DEFAULT 0 NOT NULL,
    description_html CLOB,
    description_stripped CLOB,
    description_binary BLOB,
    point NUMBER(10),
    external_source VARCHAR2(255),
    external_id VARCHAR2(255),
    type VARCHAR2(50) DEFAULT 'task' NOT NULL,
    is_epic NUMBER(1) DEFAULT 0 NOT NULL,
    type_id VARCHAR2(36),
    estimate_point_id VARCHAR2(36)
)
/
CREATE INDEX idx_issues_project ON issues (project_id)
/
CREATE INDEX idx_issues_workspace ON issues (workspace_id)
/
CREATE INDEX idx_issues_state ON issues (state_id)
/
CREATE INDEX idx_issues_parent ON issues (parent_id)
/
CREATE INDEX idx_issues_deleted_at ON issues (deleted_at)
/
CREATE INDEX idx_issues_is_epic ON issues (is_epic)
/
CREATE TABLE issue_assignees (
    id VARCHAR2(36) PRIMARY KEY,
    issue_id VARCHAR2(36) NOT NULL REFERENCES issues (id) ON DELETE CASCADE,
    assignee_id VARCHAR2(36) NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    CONSTRAINT uq_issue_assignees UNIQUE (issue_id, assignee_id)
)
/
CREATE INDEX idx_issue_assignees_issue ON issue_assignees (issue_id)
/
CREATE TABLE issue_labels (
    id VARCHAR2(36) PRIMARY KEY,
    issue_id VARCHAR2(36) NOT NULL REFERENCES issues (id) ON DELETE CASCADE,
    label_id VARCHAR2(36) NOT NULL REFERENCES labels (id) ON DELETE CASCADE,
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL
)
/
CREATE INDEX idx_issue_labels_issue ON issue_labels (issue_id)
