-- Pending email-change verifications; one row per user, code stored as an HMAC hash.
CREATE TABLE email_change_requests (
    id VARCHAR2(36) PRIMARY KEY,
    user_id VARCHAR2(36) NOT NULL,
    new_email VARCHAR2(255) NOT NULL,
    code_hash VARCHAR2(255) NOT NULL,
    attempts NUMBER(10) DEFAULT 0 NOT NULL,
    expires_at TIMESTAMP NOT NULL,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    CONSTRAINT uq_email_change_requests_user UNIQUE (user_id)
)
