using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using CoreDAL.DataAccess.Configuration;
using CoreDAL.DataAccess.Enums;
using CoreDAL.Security;
using CoreDAL.Security.Options;

namespace CoreDAL;

/// <summary>
/// CoreDAL 통합 DI 등록 헬퍼
/// Program.cs에서 builder.Services.AddCoreDAL(builder.Configuration); 한 줄로 등록 가능합니다.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// CoreDAL 전체 서비스를 등록합니다.
    /// appsettings.json의 "CoreDAL" 섹션에서 DB 연결을, "CoreDAL.Security" 섹션에서 암호화 키를 읽습니다.
    /// </summary>
    /// <param name="services">서비스 컨테이너</param>
    /// <param name="configuration">IConfiguration</param>
    /// <param name="dataAccessSection">DB 연결 설정 섹션명 (기본값: "CoreDAL")</param>
    /// <param name="securitySection">암호화 설정 섹션명 (기본값: "CoreDAL.Security")</param>
    public static IServiceCollection AddCoreDAL(
        this IServiceCollection services,
        IConfiguration configuration,
        string dataAccessSection = "CoreDAL",
        string securitySection = "CoreDAL.Security")
    {
        if (services == null) throw new ArgumentNullException(nameof(services));
        if (configuration == null) throw new ArgumentNullException(nameof(configuration));

        // Security 등록
        var securityOptions = configuration.GetSection(securitySection).Get<CoreDALSecurityOptions>()
            ?? new CoreDALSecurityOptions();
        securityOptions.Validate();

        services.AddSingleton(securityOptions);
        services.AddSingleton<IConnectionStringProtector, AesConnectionStringProtector>();

        // DataAccess 등록 (IServiceProvider 팩토리 오버로드 사용 → BuildServiceProvider 불필요)
        services.AddDapperProcedures((sp, options) =>
        {
            var protector = sp.GetRequiredService<IConnectionStringProtector>();
            var section = configuration.GetSection(dataAccessSection);

            options.DefaultCommandTimeout = section.GetValue<int>("defaultCommandTimeout", 30);
            options.EnableQueryLogging = section.GetValue<bool>("enableQueryLogging", false);
            options.EnablePerformanceLogging = section.GetValue<bool>("enablePerformanceLogging", false);
            options.EnableMetadataCache = section.GetValue<bool>("enableMetadataCache", true);
            options.CacheExpirationMinutes = section.GetValue<int>("cacheExpirationMinutes", 60);

            var connections = section.GetSection("connections").GetChildren();
            foreach (var conn in connections)
            {
                var name = conn["name"] ?? "Default";
                var rawConnectionString = conn["connectionString"] ?? string.Empty;
                var connectionString = protector.Decrypt(rawConnectionString);

                var dbTypeStr = conn["databaseType"] ?? "SqlServer";
                var dbType = Enum.TryParse<DatabaseType>(dbTypeStr, true, out var parsed)
                    ? parsed
                    : DatabaseType.SqlServer;

                options.AddConnection(name, connectionString, dbType);
            }
        });

        return services;
    }

    /// <summary>
    /// 환경 변수에서 암호화 키를 읽어 CoreDAL 서비스를 등록합니다.
    /// CI/CD 파이프라인이나 컨테이너 환경에서 유용합니다.
    /// </summary>
    /// <param name="services">서비스 컨테이너</param>
    /// <param name="configuration">IConfiguration (DB 연결 정보용)</param>
    /// <param name="keyEnvironmentVariable">암호화 키 환경 변수명 (기본값: "COREDAL_ENCRYPTION_KEY")</param>
    /// <param name="dataAccessSection">DB 연결 설정 섹션명 (기본값: "CoreDAL")</param>
    public static IServiceCollection AddCoreDALFromEnvironment(
        this IServiceCollection services,
        IConfiguration configuration,
        string keyEnvironmentVariable = "COREDAL_ENCRYPTION_KEY",
        string dataAccessSection = "CoreDAL")
    {
        if (services == null) throw new ArgumentNullException(nameof(services));
        if (configuration == null) throw new ArgumentNullException(nameof(configuration));

        var key = Environment.GetEnvironmentVariable(keyEnvironmentVariable);
        if (string.IsNullOrEmpty(key))
        {
            throw new InvalidOperationException(
                $"Environment variable '{keyEnvironmentVariable}' not found or empty. " +
                "Please set the environment variable with your CoreDAL encryption key.");
        }

        var securityOptions = new CoreDALSecurityOptions { EncryptionKey = key };
        securityOptions.Validate();

        services.AddSingleton(securityOptions);
        services.AddSingleton<IConnectionStringProtector, AesConnectionStringProtector>();

        services.AddDapperProcedures((sp, options) =>
        {
            var protector = sp.GetRequiredService<IConnectionStringProtector>();
            var section = configuration.GetSection(dataAccessSection);

            options.DefaultCommandTimeout = section.GetValue<int>("defaultCommandTimeout", 30);
            options.EnableQueryLogging = section.GetValue<bool>("enableQueryLogging", false);
            options.EnablePerformanceLogging = section.GetValue<bool>("enablePerformanceLogging", false);
            options.EnableMetadataCache = section.GetValue<bool>("enableMetadataCache", true);
            options.CacheExpirationMinutes = section.GetValue<int>("cacheExpirationMinutes", 60);

            var connections = section.GetSection("connections").GetChildren();
            foreach (var conn in connections)
            {
                var name = conn["name"] ?? "Default";
                var rawConnectionString = conn["connectionString"] ?? string.Empty;
                var connectionString = protector.Decrypt(rawConnectionString);

                var dbTypeStr = conn["databaseType"] ?? "SqlServer";
                var dbType = Enum.TryParse<DatabaseType>(dbTypeStr, true, out var parsed)
                    ? parsed
                    : DatabaseType.SqlServer;

                options.AddConnection(name, connectionString, dbType);
            }
        });

        return services;
    }
}
