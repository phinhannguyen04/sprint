-- Direct (1:1) chat messages between members of the same workspace.
CREATE TABLE direct_messages (
    id VARCHAR2(36) PRIMARY KEY,
    workspace_id VARCHAR2(36) NOT NULL REFERENCES workspaces (id) ON DELETE CASCADE,
    sender_id VARCHAR2(36) NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    receiver_id VARCHAR2(36) NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    body CLOB NOT NULL,
    read_at TIMESTAMP,
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL
)
/
CREATE INDEX idx_direct_messages_pair ON direct_messages (workspace_id, sender_id, receiver_id, created_at)
/
CREATE INDEX idx_direct_messages_receiver ON direct_messages (workspace_id, receiver_id, read_at)
