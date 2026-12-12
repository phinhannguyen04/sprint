-- Oracle port of instance_settings (key -> JSON section). Seeds the same defaults as the Go migrations.
CREATE TABLE instance_settings (
    setting_key VARCHAR2(64) PRIMARY KEY,
    setting_value CLOB DEFAULT '{}' NOT NULL CHECK (setting_value IS JSON),
    created_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL,
    updated_at TIMESTAMP DEFAULT SYS_EXTRACT_UTC(SYSTIMESTAMP) NOT NULL
)
/
INSERT INTO instance_settings (setting_key, setting_value) VALUES ('general', '{"instance_name":"","admin_email":"","instance_id":""}')
/
INSERT INTO instance_settings (setting_key, setting_value) VALUES ('email', '{"host":"","port":"587","sender_email":"","security":"TLS","username":"","password_set":false}')
/
INSERT INTO instance_settings (setting_key, setting_value) VALUES ('auth', '{"allow_public_signup":true,"magic_code":true,"password":true,"google":false,"github":false,"gitlab":false}')
/
INSERT INTO instance_settings (setting_key, setting_value) VALUES ('ai', '{"model":"gpt-4o-mini","api_key_set":false}')
/
INSERT INTO instance_settings (setting_key, setting_value) VALUES ('image', '{"unsplash_access_key_set":false}')
/
INSERT INTO instance_settings (setting_key, setting_value) VALUES ('github_app', '{"app_id":"","app_name":"","client_id":"","client_secret_set":false,"private_key_set":false,"webhook_secret_set":false}')
