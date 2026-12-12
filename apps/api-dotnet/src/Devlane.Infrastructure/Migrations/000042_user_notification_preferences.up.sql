-- Account/workspace/project-scoped notification toggles (in-app + email). Scope uniqueness is enforced by the store
-- (Oracle unique indexes treat NULL scope columns as distinct).
CREATE TABLE user_notification_preferences (
    id VARCHAR2(36) PRIMARY KEY,
    user_id VARCHAR2(36) NOT NULL,
    workspace_id VARCHAR2(36),
    project_id VARCHAR2(36),
    property_change NUMBER(1) DEFAULT 1 NOT NULL,
    state_change NUMBER(1) DEFAULT 1 NOT NULL,
    comment_enabled NUMBER(1) DEFAULT 1 NOT NULL,
    mention NUMBER(1) DEFAULT 1 NOT NULL,
    issue_completed NUMBER(1) DEFAULT 1 NOT NULL,
    email_property_change NUMBER(1) DEFAULT 1 NOT NULL,
    email_state_change NUMBER(1) DEFAULT 1 NOT NULL,
    email_comment NUMBER(1) DEFAULT 1 NOT NULL,
    email_mention NUMBER(1) DEFAULT 1 NOT NULL,
    email_issue_completed NUMBER(1) DEFAULT 1 NOT NULL,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL
)
/
CREATE INDEX idx_user_notif_prefs_user ON user_notification_preferences (user_id)
