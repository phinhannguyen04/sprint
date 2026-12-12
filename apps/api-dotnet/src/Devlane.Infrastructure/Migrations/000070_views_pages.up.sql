-- Oracle port of issue_views, pages, project_pages, page_versions, stickies, workspace_user_links.
-- "access" is an Oracle reserved word, so the column is named access_level (DTOs still emit "access").
CREATE TABLE issue_views (
    id VARCHAR2(36) PRIMARY KEY,
    name VARCHAR2(255 CHAR) NOT NULL,
    description CLOB,
    query CLOB DEFAULT '{}' NOT NULL CHECK (query IS JSON),
    filters CLOB CHECK (filters IS JSON),
    display_filters CLOB CHECK (display_filters IS JSON),
    display_properties CLOB CHECK (display_properties IS JSON),
    rich_filters CLOB CHECK (rich_filters IS JSON),
    access_level NUMBER(5) DEFAULT 1 NOT NULL,
    sort_order BINARY_DOUBLE DEFAULT 65535 NOT NULL,
    logo_props CLOB CHECK (logo_props IS JSON),
    owned_by_id VARCHAR2(36) NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    is_locked NUMBER(1) DEFAULT 0 NOT NULL,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    project_id VARCHAR2(36) REFERENCES projects (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL
)
/
CREATE INDEX idx_issue_views_workspace ON issue_views (workspace_id)
/
CREATE INDEX idx_issue_views_project ON issue_views (project_id)
/
CREATE TABLE pages (
    id VARCHAR2(36) PRIMARY KEY,
    name VARCHAR2(4000),
    description_html CLOB,
    description_json CLOB CHECK (description_json IS JSON),
    description_stripped CLOB,
    owned_by_id VARCHAR2(36) NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    access_level NUMBER(5) DEFAULT 0 NOT NULL,
    color VARCHAR2(255),
    parent_id VARCHAR2(36) REFERENCES pages (id) ON DELETE CASCADE,
    archived_at TIMESTAMP,
    is_locked NUMBER(1) DEFAULT 0 NOT NULL,
    view_props CLOB CHECK (view_props IS JSON),
    logo_props CLOB CHECK (logo_props IS JSON),
    is_global NUMBER(1) DEFAULT 0 NOT NULL,
    moved_to_page VARCHAR2(36),
    moved_to_project VARCHAR2(36),
    sort_order BINARY_DOUBLE DEFAULT 65535 NOT NULL,
    external_id VARCHAR2(255),
    external_source VARCHAR2(255),
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL
)
/
CREATE INDEX idx_pages_workspace ON pages (workspace_id)
/
CREATE INDEX idx_pages_parent ON pages (parent_id)
/
CREATE TABLE project_pages (
    id VARCHAR2(36) PRIMARY KEY,
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    page_id VARCHAR2(36) NOT NULL REFERENCES pages (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    CONSTRAINT uq_project_pages UNIQUE (project_id, page_id)
)
/
CREATE INDEX idx_project_pages_page ON project_pages (page_id)
/
CREATE TABLE page_versions (
    id VARCHAR2(36) PRIMARY KEY,
    page_id VARCHAR2(36) NOT NULL REFERENCES pages (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    last_saved_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    owned_by_id VARCHAR2(36) NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    description_html CLOB,
    description_stripped CLOB,
    description_json CLOB CHECK (description_json IS JSON),
    sub_pages_data CLOB CHECK (sub_pages_data IS JSON),
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL
)
/
CREATE INDEX idx_page_versions_page ON page_versions (page_id)
/
CREATE TABLE stickies (
    id VARCHAR2(36) PRIMARY KEY,
    name VARCHAR2(255 CHAR) NOT NULL,
    color VARCHAR2(50) DEFAULT '#0d0d0d' NOT NULL,
    description CLOB,
    sort_order BINARY_DOUBLE DEFAULT 65535 NOT NULL,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    owner_id VARCHAR2(36) NOT NULL REFERENCES users (id) ON DELETE CASCADE
)
/
CREATE INDEX idx_stickies_workspace ON stickies (workspace_id)
/
CREATE TABLE workspace_user_links (
    id VARCHAR2(36) PRIMARY KEY,
    title VARCHAR2(255 CHAR),
    url CLOB NOT NULL,
    metadata CLOB CHECK (metadata IS JSON),
    owner_id VARCHAR2(36) NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    project_id VARCHAR2(36) REFERENCES projects (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL
)
/
CREATE INDEX idx_workspace_user_links_ws ON workspace_user_links (workspace_id)
/
