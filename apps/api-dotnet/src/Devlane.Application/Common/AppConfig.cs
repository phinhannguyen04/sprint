namespace Devlane.Application.Common;

/// <summary>Mirror of Go internal/config.Config. Env var names are unchanged; DB_* now target Oracle.</summary>
public sealed class AppConfig
{
    public string Env { get; init; } = "development";
    public string ServerPort { get; init; } = "8080";

    // Oracle (replaces PostgreSQL DB_HOST/DB_PORT/DB_NAME...). DB_NAME is the Oracle service name.
    public string DbHost { get; init; } = "localhost";
    public string DbPort { get; init; } = "1521";
    public string DbUser { get; init; } = "devlane";
    public string DbPassword { get; init; } = "devlane";
    public string DbName { get; init; } = "FREEPDB1";

    public string RedisAddr { get; init; } = "localhost:6379";
    public string RabbitMqUrl { get; init; } = "amqp://guest:guest@localhost:5672/";
    public string MinioEndpoint { get; init; } = "localhost:9000";
    public string MinioAccessKeyId { get; init; } = "minioadmin";
    public string MinioSecretAccessKey { get; init; } = "minioadmin";
    public string MinioBucket { get; init; } = "devlane";
    public bool MinioUseSsl { get; init; }

    public string CorsAllowOrigin { get; init; } = "http://localhost:5173";
    public string AppBaseUrl { get; init; } = "";
    public string ApiPublicUrl { get; init; } = "";
    public string MagicCodeSecret { get; init; } = "";

    public string OracleConnectionString =>
        $"User Id={DbUser};Password={DbPassword};Data Source={DbHost}:{DbPort}/{DbName}";

    /// <summary>Đọc cấu hình từ biến môi trường, dùng giá trị mặc định khi thiếu và kiểm tra các bí mật bắt buộc ngoài môi trường development.</summary>
    public static AppConfig Load()
    {
        var env = E("ENV", "development");
        var cfg = new AppConfig
        {
            Env = env,
            ServerPort = E("SERVER_PORT", "8080"),
            DbHost = E("DB_HOST", "localhost"),
            DbPort = E("DB_PORT", "1521"),
            DbUser = E("DB_USER", "devlane"),
            DbPassword = E("DB_PASSWORD", "devlane"),
            DbName = E("DB_NAME", "FREEPDB1"),
            RedisAddr = E("REDIS_ADDR", "localhost:6379"),
            RabbitMqUrl = E("RABBITMQ_URL", "amqp://guest:guest@localhost:5672/"),
            MinioEndpoint = E("MINIO_ENDPOINT", "localhost:9000"),
            MinioAccessKeyId = E("MINIO_ACCESS_KEY_ID", "minioadmin"),
            MinioSecretAccessKey = E("MINIO_SECRET_ACCESS_KEY", "minioadmin"),
            MinioBucket = E("MINIO_BUCKET", "devlane"),
            MinioUseSsl = E("MINIO_USE_SSL", "") is "true" or "1",
            CorsAllowOrigin = E("CORS_ORIGIN", "http://localhost:5173"),
            AppBaseUrl = E("APP_BASE_URL", ""),
            ApiPublicUrl = E("API_PUBLIC_URL", ""),
            MagicCodeSecret = E("MAGIC_CODE_SECRET", ""),
        };

        // Fail closed outside development (same rule as the Go service).
        if (env != "development")
        {
            var missing = new List<string>();
            if (cfg.MagicCodeSecret == "")
            {
                missing.Add("MAGIC_CODE_SECRET");
            }
            var key = Environment.GetEnvironmentVariable("INSTANCE_ENCRYPTION_KEY") ?? "";
            if (key == "")
            {
                missing.Add("INSTANCE_ENCRYPTION_KEY");
            }
            if (missing.Count > 0)
            {
                throw new InvalidOperationException($"missing required production secrets [{string.Join(", ", missing)}]");
            }
            if (key.Length < 16 || key is "change-me-generate-a-random-key" or "change-me" or "changeme")
            {
                throw new InvalidOperationException("INSTANCE_ENCRYPTION_KEY is a placeholder or too short");
            }
        }
        return cfg;
    }

    /// <summary>Đọc một biến môi trường, trả về giá trị mặc định nếu rỗng.</summary>
    private static string E(string k, string d) =>
        Environment.GetEnvironmentVariable(k) is { Length: > 0 } v ? v : d;
}
