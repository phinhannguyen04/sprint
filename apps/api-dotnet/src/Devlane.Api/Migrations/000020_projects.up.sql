-- Oracle port of projects, project_members, project_member_invites, states, labels, user_favorites.
-- Reserved words kept faithful to Postgres by quoting: states."group", states."default".
CREATE TABLE projects (
    id VARCHAR2(36) PRIMARY KEY,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    name VARCHAR2(255 CHAR) NOT NULL,
    description CLOB,
    identifier VARCHAR2(12 CHAR),
    slug VARCHAR2(100),
    network NUMBER(5) DEFAULT 2 NOT NULL,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    default_assignee_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    project_lead_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    emoji VARCHAR2(10 CHAR),
    icon_prop CLOB CHECK (icon_prop IS JSON),
    module_view NUMBER(1) DEFAULT 1 NOT NULL,
    cycle_view NUMBER(1) DEFAULT 1 NOT NULL,
    issue_views_view NUMBER(1) DEFAULT 1 NOT NULL,
    page_view NUMBER(1) DEFAULT 1 NOT NULL,
    intake_view NUMBER(1) DEFAULT 1 NOT NULL,
    is_time_tracking_enabled NUMBER(1) DEFAULT 0 NOT NULL,
    is_issue_type_enabled NUMBER(1) DEFAULT 0 NOT NULL,
    guest_view_all_features NUMBER(1) DEFAULT 0 NOT NULL,
    cover_image CLOB,
    archive_in NUMBER(10) DEFAULT 0 NOT NULL,
    close_in NUMBER(10) DEFAULT 0 NOT NULL,
    logo_props CLOB CHECK (logo_props IS JSON),
    archived_at TIMESTAMP,
    timezone VARCHAR2(255) DEFAULT 'UTC' NOT NULL,
    external_source VARCHAR2(255),
    external_id VARCHAR2(255),
    description_text CLOB,
    description_html CLOB,
    CONSTRAINT uq_projects_name_ws UNIQUE (name, workspace_id)
)
/
CREATE INDEX idx_projects_workspace ON projects (workspace_id)
/
CREATE INDEX idx_projects_deleted_at ON projects (deleted_at)
/
CREATE TABLE project_members (
    id VARCHAR2(36) PRIMARY KEY,
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    member_id VARCHAR2(36) REFERENCES users (id) ON DELETE CASCADE,
    role NUMBER(5) DEFAULT 5 NOT NULL,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    CONSTRAINT uq_project_members UNIQUE (project_id, member_id)
)
/
CREATE INDEX idx_project_members_project ON project_members (project_id)
/
CREATE INDEX idx_project_members_workspace ON project_members (workspace_id)
/
CREATE INDEX idx_project_members_member ON project_members (member_id)
/
CREATE TABLE project_member_invites (
    id VARCHAR2(36) PRIMARY KEY,
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    email VARCHAR2(255) NOT NULL,
    accepted NUMBER(1) DEFAULT 0 NOT NULL,
    token VARCHAR2(255) NOT NULL,
    message CLOB,
    responded_at TIMESTAMP,
    role NUMBER(5) DEFAULT 5 NOT NULL,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL
)
/
CREATE INDEX idx_project_invites_project ON project_member_invites (project_id)
/
CREATE INDEX idx_project_invites_token ON project_member_invites (token)
/
CREATE INDEX idx_project_invites_email ON project_member_invites (email)
/
CREATE TABLE states (
    id VARCHAR2(36) PRIMARY KEY,
    name VARCHAR2(255 CHAR) NOT NULL,
    description CLOB,
    color VARCHAR2(255) NOT NULL,
    slug VARCHAR2(100),
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    sequence BINARY_DOUBLE DEFAULT 65535 NOT NULL,
    "group" VARCHAR2(50) DEFAULT 'backlog',
    is_triage NUMBER(1) DEFAULT 0 NOT NULL,
    "default" NUMBER(1) DEFAULT 0 NOT NULL,
    external_source VARCHAR2(255),
    external_id VARCHAR2(255),
    CONSTRAINT uq_states_name_project UNIQUE (name, project_id)
)
/
CREATE INDEX idx_states_project ON states (project_id)
/
CREATE INDEX idx_states_workspace ON states (workspace_id)
/
ALTER TABLE projects ADD default_state_id VARCHAR2(36) REFERENCES states (id) ON DELETE SET NULL
/
CREATE TABLE labels (
    id VARCHAR2(36) PRIMARY KEY,
    name VARCHAR2(255 CHAR) NOT NULL,
    description CLOB,
    project_id VARCHAR2(36) REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    parent_id VARCHAR2(36) REFERENCES labels (id) ON DELETE SET NULL,
    color VARCHAR2(255),
    sort_order BINARY_DOUBLE DEFAULT 65535 NOT NULL,
    external_source VARCHAR2(255),
    external_id VARCHAR2(255)
)
/
CREATE INDEX idx_labels_project ON labels (project_id)
/
CREATE INDEX idx_labels_workspace ON labels (workspace_id)
/
CREATE UNIQUE INDEX idx_labels_ws_name_no_project ON labels (
    CASE WHEN project_id IS NULL AND deleted_at IS NULL THEN workspace_id END,
    CASE WHEN project_id IS NULL AND deleted_at IS NULL THEN name END)
/
CREATE UNIQUE INDEX idx_labels_project_name_live ON labels (
    CASE WHEN project_id IS NOT NULL AND deleted_at IS NULL THEN project_id END,
    CASE WHEN project_id IS NOT NULL AND deleted_at IS NULL THEN name END)
/
CREATE TABLE user_favorites (
    id VARCHAR2(36) PRIMARY KEY,
    name VARCHAR2(255 CHAR) NOT NULL,
    type VARCHAR2(50) NOT NULL,
    entity_type VARCHAR2(50) NOT NULL,
    entity_identifier VARCHAR2(36) NOT NULL,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    project_id VARCHAR2(36) REFERENCES projects (id) ON DELETE CASCADE,
    user_id VARCHAR2(36) NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    parent_id VARCHAR2(36) REFERENCES user_favorites (id) ON DELETE CASCADE,
    is_folder NUMBER(1) DEFAULT 0 NOT NULL,
    sort_order BINARY_DOUBLE DEFAULT 65535 NOT NULL
)
/
CREATE UNIQUE INDEX idx_user_fav_entity ON user_favorites (user_id, entity_type, entity_identifier)
/
CREATE INDEX idx_user_fav_workspace ON user_favorites (workspace_id)
