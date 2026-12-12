-- Oracle port of the issue-related tables (comments, activities, relations, subscribers, reactions, description versions,
-- links, file assets/attachments, recent visits).
-- Renamed columns (Oracle reserved words): issue_comments.comment -> comment_text, issue_comments.access -> comment_access, issue_activities.comment -> comment_text.
CREATE TABLE issue_comments (
    id VARCHAR2(36) PRIMARY KEY,
    issue_id VARCHAR2(36) NOT NULL REFERENCES issues (id) ON DELETE CASCADE,
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    comment_text CLOB,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    comment_stripped CLOB,
    comment_json CLOB CHECK (comment_json IS JSON),
    comment_html CLOB,
    actor_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    comment_access VARCHAR2(100) DEFAULT 'INTERNAL' NOT NULL,
    edited_at TIMESTAMP,
    parent_id VARCHAR2(36) REFERENCES issue_comments (id) ON DELETE CASCADE,
    external_source VARCHAR2(255),
    external_id VARCHAR2(255),
    attachments CLOB CHECK (attachments IS JSON),
    description_id VARCHAR2(36)
)
/
CREATE INDEX idx_issue_comments_issue ON issue_comments (issue_id)
/
CREATE INDEX idx_issue_comments_creator ON issue_comments (created_by_id)
/
CREATE TABLE issue_activities (
    id VARCHAR2(36) PRIMARY KEY,
    issue_id VARCHAR2(36) REFERENCES issues (id) ON DELETE CASCADE,
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    verb VARCHAR2(255) DEFAULT 'created' NOT NULL,
    field VARCHAR2(255),
    old_value CLOB,
    new_value CLOB,
    comment_text CLOB,
    attachments CLOB CHECK (attachments IS JSON),
    issue_comment_id VARCHAR2(36) REFERENCES issue_comments (id) ON DELETE SET NULL,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    actor_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    old_identifier VARCHAR2(36),
    new_identifier VARCHAR2(36),
    epoch BINARY_DOUBLE
)
/
CREATE INDEX idx_issue_activities_issue ON issue_activities (issue_id)
/
CREATE INDEX idx_issue_activities_actor ON issue_activities (actor_id)
/
CREATE TABLE issue_relations (
    id VARCHAR2(36) PRIMARY KEY,
    issue_id VARCHAR2(36) NOT NULL REFERENCES issues (id) ON DELETE CASCADE,
    related_issue_id VARCHAR2(36) NOT NULL REFERENCES issues (id) ON DELETE CASCADE,
    relation_type VARCHAR2(50) DEFAULT 'relates_to' NOT NULL,
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL
)
/
CREATE INDEX idx_issue_relations_issue ON issue_relations (issue_id)
/
CREATE INDEX idx_issue_relations_related ON issue_relations (related_issue_id)
/
CREATE TABLE issue_subscribers (
    id VARCHAR2(36) PRIMARY KEY,
    issue_id VARCHAR2(36) NOT NULL REFERENCES issues (id) ON DELETE CASCADE,
    subscriber_id VARCHAR2(36) NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    CONSTRAINT uq_issue_subscribers UNIQUE (issue_id, subscriber_id)
)
/
CREATE TABLE issue_reactions (
    id VARCHAR2(36) PRIMARY KEY,
    issue_id VARCHAR2(36) NOT NULL REFERENCES issues (id) ON DELETE CASCADE,
    reaction VARCHAR2(50) NOT NULL,
    actor_id VARCHAR2(36) NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    CONSTRAINT uq_issue_reactions UNIQUE (issue_id, reaction, actor_id)
)
/
CREATE TABLE comment_reactions (
    id VARCHAR2(36) PRIMARY KEY,
    comment_id VARCHAR2(36) NOT NULL REFERENCES issue_comments (id) ON DELETE CASCADE,
    reaction VARCHAR2(50) NOT NULL,
    actor_id VARCHAR2(36) NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    CONSTRAINT uq_comment_reactions UNIQUE (comment_id, reaction, actor_id)
)
/
CREATE TABLE issue_description_versions (
    id VARCHAR2(36) PRIMARY KEY,
    issue_id VARCHAR2(36) NOT NULL REFERENCES issues (id) ON DELETE CASCADE,
    description_html CLOB,
    description_json CLOB CHECK (description_json IS JSON),
    description_binary BLOB,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    owned_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL
)
/
CREATE INDEX idx_issue_desc_versions_issue ON issue_description_versions (issue_id)
/
CREATE TABLE issue_links (
    id VARCHAR2(36) PRIMARY KEY,
    title VARCHAR2(255 CHAR) NOT NULL,
    url CLOB NOT NULL,
    issue_id VARCHAR2(36) NOT NULL REFERENCES issues (id) ON DELETE CASCADE,
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL
)
/
CREATE INDEX idx_issue_links_issue ON issue_links (issue_id)
/
CREATE TABLE file_assets (
    id VARCHAR2(36) PRIMARY KEY,
    attributes CLOB DEFAULT '{}' NOT NULL CHECK (attributes IS JSON),
    asset VARCHAR2(800) NOT NULL,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    user_id VARCHAR2(36) REFERENCES users (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) REFERENCES workspaces (id) ON DELETE CASCADE,
    project_id VARCHAR2(36) REFERENCES projects (id) ON DELETE CASCADE,
    issue_id VARCHAR2(36) REFERENCES issues (id) ON DELETE CASCADE,
    comment_id VARCHAR2(36) REFERENCES issue_comments (id) ON DELETE CASCADE,
    entity_type VARCHAR2(255),
    entity_identifier VARCHAR2(255),
    is_deleted NUMBER(1) DEFAULT 0 NOT NULL,
    is_archived NUMBER(1) DEFAULT 0 NOT NULL,
    external_id VARCHAR2(255),
    external_source VARCHAR2(255),
    asset_size BINARY_DOUBLE DEFAULT 0 NOT NULL,
    is_uploaded NUMBER(1) DEFAULT 0 NOT NULL,
    storage_metadata CLOB CHECK (storage_metadata IS JSON)
)
/
CREATE INDEX idx_file_assets_deleted_at ON file_assets (deleted_at)
/
CREATE INDEX idx_file_assets_issue ON file_assets (issue_id)
/
CREATE TABLE issue_attachments (
    id VARCHAR2(36) PRIMARY KEY,
    issue_id VARCHAR2(36) NOT NULL REFERENCES issues (id) ON DELETE CASCADE,
    asset_id VARCHAR2(36) NOT NULL REFERENCES file_assets (id) ON DELETE CASCADE,
    attributes CLOB CHECK (attributes IS JSON),
    external_source VARCHAR2(255),
    external_id VARCHAR2(255),
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL
)
/
CREATE INDEX idx_issue_attachments_issue ON issue_attachments (issue_id)
/
CREATE TABLE user_recent_visits (
    id VARCHAR2(36) PRIMARY KEY,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    project_id VARCHAR2(36) REFERENCES projects (id) ON DELETE CASCADE,
    user_id VARCHAR2(36) NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    entity_identifier VARCHAR2(36),
    entity_name VARCHAR2(30) NOT NULL,
    last_visited_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL
)
/
CREATE INDEX idx_user_recent_visits_user ON user_recent_visits (user_id, workspace_id)
