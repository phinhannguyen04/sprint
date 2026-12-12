-- Oracle port of 000001_init_schema (users + sessions only; the remaining tables follow in later scripts).
-- Type mapping: UUID -> VARCHAR2(36), BOOLEAN -> NUMBER(1), TIMESTAMPTZ -> TIMESTAMP (UTC), TEXT -> CLOB / VARCHAR2.
-- Oracle stores '' as NULL, so string columns that Go defaulted to '' are nullable here and read back as null.
CREATE TABLE users (
    id VARCHAR2(36) PRIMARY KEY,
    password VARCHAR2(128) NOT NULL,
    last_login TIMESTAMP,
    username VARCHAR2(128) NOT NULL,
    mobile_number VARCHAR2(255),
    email VARCHAR2(255),
    first_name VARCHAR2(255),
    last_name VARCHAR2(255),
    avatar CLOB,
    date_joined TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    is_superuser NUMBER(1) DEFAULT 0 NOT NULL,
    is_active NUMBER(1) DEFAULT 1 NOT NULL,
    is_staff NUMBER(1) DEFAULT 0 NOT NULL,
    is_email_verified NUMBER(1) DEFAULT 0 NOT NULL,
    is_password_autoset NUMBER(1) DEFAULT 0 NOT NULL,
    is_onboarded NUMBER(1) DEFAULT 0 NOT NULL,
    user_timezone VARCHAR2(255) DEFAULT 'UTC' NOT NULL,
    display_name VARCHAR2(255),
    cover_image CLOB,
    deleted_at TIMESTAMP,
    CONSTRAINT uq_users_username UNIQUE (username),
    CONSTRAINT uq_users_email UNIQUE (email)
)
/
CREATE INDEX idx_users_deleted_at ON users (deleted_at)
/
CREATE TABLE sessions (
    session_key VARCHAR2(40) PRIMARY KEY,
    session_data CLOB NOT NULL,
    expire_date TIMESTAMP NOT NULL
)
/
CREATE INDEX idx_sessions_expire ON sessions (expire_date)
