namespace CoreDAL.Security.Options;

/// <summary>
/// CoreDAL 연결 문자열 암호화 옵션
/// appsettings.json의 "CoreDAL.Security" 섹션에 대응됩니다.
/// </summary>
public class CoreDALSecurityOptions
{
    /// <summary>
    /// AES-256 암호화에 사용할 키 (최소 16자 이상)
    /// </summary>
    public string EncryptionKey { get; set; } = string.Empty;

    /// <summary>
    /// appsettings.json 파일 경로 (AppSettingsJsonWriter 사용 시)
    /// 미지정 시 AppContext.BaseDirectory의 appsettings.json 사용
    /// </summary>
    public string? AppSettingsPath { get; set; }

    /// <summary>
    /// 시작 시 평문 연결 문자열을 자동 암호화하여 appsettings.json에 저장할지 여부
    /// </summary>
    public bool EnableAutoEncryption { get; set; } = false;

    /// <summary>
    /// 자동 암호화 대상 연결 문자열 구성 경로 (예: "CoreDAL:connections:0:connectionString")
    /// EnableAutoEncryption이 true일 때 사용됩니다.
    /// </summary>
    public string? ConnectionStringConfigPath { get; set; }

    /// <summary>
    /// 옵션 유효성 검증
    /// </summary>
    /// <exception cref="InvalidOperationException">EncryptionKey가 없거나 너무 짧을 때</exception>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(EncryptionKey))
        {
            throw new InvalidOperationException(
                "CoreDAL.Security:encryptionKey is required. " +
                "Set it via appsettings.json, environment variables, or User Secrets.");
        }

        if (EncryptionKey.Length < 16)
        {
            throw new InvalidOperationException(
                $"CoreDAL.Security:encryptionKey must be at least 16 characters long. Current length: {EncryptionKey.Length}");
        }

        if (EnableAutoEncryption && string.IsNullOrWhiteSpace(ConnectionStringConfigPath))
        {
            throw new InvalidOperationException(
                "CoreDAL.Security:connectionStringConfigPath is required when enableAutoEncryption is true.");
        }
    }
}
