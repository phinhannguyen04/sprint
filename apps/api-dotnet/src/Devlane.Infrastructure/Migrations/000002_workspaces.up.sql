-- Oracle port of workspaces + workspace_members (core columns; JSONB prop columns come with the features that use them).
CREATE TABLE workspaces (
    id VARCHAR2(36) PRIMARY KEY,
    name VARCHAR2(255) NOT NULL,
    logo CLOB,
    slug VARCHAR2(100) NOT NULL,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    owner_id VARCHAR2(36) NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    organization_size VARCHAR2(50),
    timezone VARCHAR2(255) DEFAULT 'UTC' NOT NULL,
    background_color VARCHAR2(255),
    CONSTRAINT uq_workspaces_slug UNIQUE (slug)
)
/
CREATE TABLE workspace_members (
    id VARCHAR2(36) PRIMARY KEY,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    member_id VARCHAR2(36) NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    role NUMBER(5) DEFAULT 5 NOT NULL,
    is_active NUMBER(1) DEFAULT 1 NOT NULL,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    CONSTRAINT uq_workspace_members UNIQUE (workspace_id, member_id)
)
/
CREATE INDEX idx_workspace_members_ws ON workspace_members (workspace_id)
/
CREATE INDEX idx_workspace_members_member ON workspace_members (member_id)
