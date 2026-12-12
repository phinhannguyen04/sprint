-- WorkspaceExtras: workspace invitations.
CREATE TABLE workspace_member_invites (
    id VARCHAR2(36) PRIMARY KEY,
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
CREATE INDEX idx_workspace_member_invites_workspace ON workspace_member_invites (workspace_id)
/
CREATE INDEX idx_workspace_member_invites_token ON workspace_member_invites (token)
/
CREATE INDEX idx_workspace_member_invites_email ON workspace_member_invites (email)
