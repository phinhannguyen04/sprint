-- Instance admins keyed on user_id (single-instance, no instances FK). role uses the shared 5/10/15/20 levels.
CREATE TABLE instance_admins (
    id VARCHAR2(36) PRIMARY KEY,
    user_id VARCHAR2(36) NOT NULL,
    role NUMBER(5) DEFAULT 20 NOT NULL,
    is_verified NUMBER(1) DEFAULT 0 NOT NULL,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP
)
/
CREATE UNIQUE INDEX idx_instance_admins_user_active ON instance_admins (CASE WHEN deleted_at IS NULL THEN user_id END)
/
CREATE INDEX idx_instance_admins_user ON instance_admins (user_id)
