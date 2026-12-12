-- Oracle port of estimates, estimate_points, intakes, intake_issues, poker_rounds, poker_votes.
-- estimate_points.key/value are stored as point_key/point_value (reserved-word safety) and mapped back in the DTO.
CREATE TABLE estimates (
    id VARCHAR2(36) PRIMARY KEY,
    name VARCHAR2(255 CHAR) NOT NULL,
    description CLOB,
    type VARCHAR2(255) DEFAULT 'categories' NOT NULL,
    last_used NUMBER(1) DEFAULT 0 NOT NULL,
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL
)
/
CREATE INDEX idx_estimates_project ON estimates (project_id)
/
CREATE TABLE estimate_points (
    id VARCHAR2(36) PRIMARY KEY,
    estimate_id VARCHAR2(36) NOT NULL REFERENCES estimates (id) ON DELETE CASCADE,
    point_key NUMBER(10) DEFAULT 0 NOT NULL,
    description CLOB,
    point_value VARCHAR2(255 CHAR) NOT NULL,
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL
)
/
CREATE INDEX idx_estimate_points_estimate ON estimate_points (estimate_id)
/
CREATE TABLE intakes (
    id VARCHAR2(36) PRIMARY KEY,
    name VARCHAR2(255 CHAR) NOT NULL,
    description CLOB,
    is_default NUMBER(1) DEFAULT 0 NOT NULL,
    view_props CLOB CHECK (view_props IS JSON),
    logo_props CLOB CHECK (logo_props IS JSON),
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL
)
/
CREATE UNIQUE INDEX ux_intakes_default_per_project ON intakes (CASE WHEN is_default = 1 AND deleted_at IS NULL THEN project_id END)
/
CREATE TABLE intake_issues (
    id VARCHAR2(36) PRIMARY KEY,
    intake_id VARCHAR2(36) NOT NULL REFERENCES intakes (id) ON DELETE CASCADE,
    issue_id VARCHAR2(36) NOT NULL REFERENCES issues (id) ON DELETE CASCADE,
    status NUMBER(10) DEFAULT -2 NOT NULL,
    snoozed_till TIMESTAMP,
    duplicate_to_id VARCHAR2(36) REFERENCES issues (id) ON DELETE SET NULL,
    source VARCHAR2(255) DEFAULT 'IN_APP',
    source_email CLOB,
    external_source VARCHAR2(255),
    external_id VARCHAR2(255),
    extra CLOB CHECK (extra IS JSON),
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    deleted_at TIMESTAMP,
    created_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL,
    updated_by_id VARCHAR2(36) REFERENCES users (id) ON DELETE SET NULL
)
/
CREATE INDEX idx_intake_issues_project ON intake_issues (project_id)
/
CREATE INDEX idx_intake_issues_issue ON intake_issues (issue_id)
/
CREATE TABLE poker_rounds (
    id VARCHAR2(36) PRIMARY KEY,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    project_id VARCHAR2(36) NOT NULL REFERENCES projects (id) ON DELETE CASCADE,
    issue_id VARCHAR2(36) NOT NULL REFERENCES issues (id) ON DELETE CASCADE,
    status VARCHAR2(16) DEFAULT 'voting' NOT NULL,
    started_by_id VARCHAR2(36) NOT NULL,
    final_value VARCHAR2(32 CHAR),
    final_estimate_point_id VARCHAR2(36),
    revealed_at TIMESTAMP,
    finalized_at TIMESTAMP,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL
)
/
CREATE INDEX idx_poker_rounds_issue ON poker_rounds (issue_id, created_at)
/
CREATE TABLE poker_votes (
    id VARCHAR2(36) PRIMARY KEY,
    round_id VARCHAR2(36) NOT NULL REFERENCES poker_rounds (id) ON DELETE CASCADE,
    user_id VARCHAR2(36) NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    vote_value VARCHAR2(32 CHAR) NOT NULL,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    CONSTRAINT uq_poker_votes_round_user UNIQUE (round_id, user_id)
)
