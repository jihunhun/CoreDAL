using System;
using System.Data;
using System.Data.Common;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CoreDAL.DataAccess.Configuration;
using CoreDAL.SettingsUI.Configuration;
using CoreDAL.SettingsUI.Models;
using CoreDAL.SettingsUI.Services;
using Microsoft.AspNetCore.Http;

namespace CoreDAL.SettingsUI.Middleware
{
    /// <summary>
    /// CoreDALSettingsUI 미들웨어
    /// </summary>
    public class CoreDALSettingsUIMiddleware
    {
        private readonly CoreDALSettingsUIOptions _options;
        private readonly SettingsFileService _settingsService;

        // JSON 직렬화 옵션 (enum을 문자열로 처리)
        private static readonly JsonSerializerOptions _jsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            // Enum은 PascalCase로 송수신 (HTML과 appsettings.json 표준)
            Converters = { new JsonStringEnumConverter(null) }
        };

        // 내장 HTML 캐시
        private static readonly Lazy<string> _indexHtml = new(() =>
        {
            var assembly = typeof(CoreDALSettingsUIMiddleware).Assembly;
            var resourceName = "CoreDAL.SettingsUI.Assets.index.html";
            
            using var stream = assembly.GetManifestResourceStream(resourceName);
            if (stream == null)
                throw new InvalidOperationException($"Embedded resource '{resourceName}' not found");
            
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        });

        public CoreDALSettingsUIMiddleware(
            RequestDelegate next,
            CoreDALSettingsUIOptions options)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _settingsService = new SettingsFileService(_options.SettingsFilePath);
        }

        public async Task InvokeAsync(HttpContext context)
        {
            // IP 검증 (로컬 전용 모드)
            if (_options.LocalHostOnly && !IsLocalRequest(context))
            {
                await WriteAccessDeniedResponse(context);
                return;
            }

            var path = context.Request.Path.Value?.TrimStart('/') ?? "";
            var method = context.Request.Method;

            try
            {
                // 라우팅
                switch (path)
                {
                    case "":
                    case "index.html":
                        await ServeHtml(context);
                        break;

                    case "api/connections" when method == "GET":
                        await GetConnections(context);
                        break;

                    case "api/connections" when method == "POST":
                        await SaveConnection(context);
                        break;

                    case var p when p.StartsWith("api/connections/") && method == "DELETE":
                        var name = Uri.UnescapeDataString(p.Replace("api/connections/", ""));
                        await DeleteConnection(context, name);
                        break;

                    case var p when p.StartsWith("api/connections/test/") && method == "POST":
                        var connectionName = Uri.UnescapeDataString(p.Replace("api/connections/test/", ""));
                        await TestConnectionByName(context, connectionName);
                        break;

                    case "api/connections/test" when method == "POST":
                        await TestConnection(context);
                        break;

                    case "api/options" when method == "GET":
                        await GetOptions(context);
                        break;

                    default:
                        context.Response.StatusCode = 404;
                        await context.Response.WriteAsync("Not Found");
                        break;
                }
            }
            catch (Exception ex)
            {
                context.Response.StatusCode = 500;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsJsonAsync(new ApiResponse
                {
                    Success = false,
                    Error = ex.Message
                }, _jsonOptions);
            }
        }

        /// <summary>
        /// HTML 페이지 서빙
        /// </summary>
        private async Task ServeHtml(HttpContext context)
        {
            context.Response.ContentType = "text/html; charset=utf-8";
            context.Response.Headers["Cache-Control"] = "no-cache, no-store, must-revalidate";
            
            var html = _indexHtml.Value.Replace("{{TITLE}}", _options.Title);
            await context.Response.WriteAsync(html);
        }

        /// <summary>
        /// 연결 목록 조회
        /// </summary>
        private async Task GetConnections(HttpContext context)
        {
            var settings = await _settingsService.ReadAsync();
            
            // 암호화된 연결 문자열 복호화 (화면 표시용)
            if (_options.EnableConnectionStringEncryption && settings?.Connections != null)
            {
                var encryptorType = typeof(global::CoreDAL.Security.IConnectionStringProtector);
                if (encryptorType != null)
                {
                    var encryptor = context.RequestServices.GetService(encryptorType);
                    
                    if (encryptor != null)
                {
                    var decryptMethod = encryptor.GetType().GetMethod("Decrypt");
                    if (decryptMethod != null)
                    {
                        foreach (var conn in settings.Connections)
                        {
                            try
                            {
                                var decrypted = decryptMethod.Invoke(encryptor, new[] { conn.ConnectionString }) as string;
                                if (!string.IsNullOrEmpty(decrypted))
                                {
                                    conn.ConnectionString = decrypted;
                                }
                            }
                            catch
                            {
                                // 복호화 실패 시 원본 유지
                            }
                        }
                    }
                    }
                }
            }
            
            // 비밀번호 마스킹 (옵션 활성화 시)
            if (_options.MaskPasswordInDisplay && settings?.Connections != null)
            {
                foreach (var conn in settings.Connections)
                {
                    conn.ConnectionString = MaskPassword(conn.ConnectionString);
                }
            }
            
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new ApiResponse
            {
                Success = true,
                Data = settings
            }, _jsonOptions);
        }

        /// <summary>
        /// 연결 저장
        /// </summary>
        private async Task SaveConnection(HttpContext context)
        {
            if (_options.ReadOnlyMode)
            {
                context.Response.StatusCode = 403;
                await context.Response.WriteAsJsonAsync(new ApiResponse
                {
                    Success = false,
                    Error = "읽기 전용 모드입니다. 설정을 변경할 수 없습니다."
                }, _jsonOptions);
                return;
            }

            var connection = await context.Request.ReadFromJsonAsync<ConnectionConfig>(_jsonOptions);
            if (connection == null || string.IsNullOrWhiteSpace(connection.Name))
            {
                context.Response.StatusCode = 400;
                await context.Response.WriteAsJsonAsync(new ApiResponse
                {
                    Success = false,
                    Error = "잘못된 요청입니다."
                }, _jsonOptions);
                return;
            }

            // ****** 패턴 감지 - 기존 비밀번호 유지
            if (Regex.IsMatch(connection.ConnectionString, @"(Password|Pwd)\s*=\s*\*+", RegexOptions.IgnoreCase))
            {
                var settings = await _settingsService.ReadAsync();
                var existingConn = settings?.Connections?.FirstOrDefault(c => c.Name == connection.Name);
                
                if (existingConn != null)
                {
                    // 기존 connection string에서 비밀번호 부분 추출
                    var passwordMatch = Regex.Match(existingConn.ConnectionString, 
                        @"(Password|Pwd)\s*=\s*[^;]+", 
                        RegexOptions.IgnoreCase);
                    
                    if (passwordMatch.Success)
                    {
                        // 새 connection string에 기존 비밀번호 적용
                        connection.ConnectionString = Regex.Replace(
                            connection.ConnectionString,
                            @"(Password|Pwd)\s*=\s*\*+",
                            passwordMatch.Value,
                            RegexOptions.IgnoreCase);
                    }
                }
                else
                {
                    // 새 연결인데 ******로 저장하려는 경우 오류
                    context.Response.StatusCode = 400;
                    await context.Response.WriteAsJsonAsync(new ApiResponse
                    {
                        Success = false,
                        Error = "새 연결은 실제 비밀번호를 입력해야 합니다."
                    }, _jsonOptions);
                    return;
                }
            }

            // 연결 문자열 암호화 (옵션 활성화 시)
            if (_options.EnableConnectionStringEncryption)
            {
                var encryptorType = typeof(global::CoreDAL.Security.IConnectionStringProtector);
                if (encryptorType != null)
                {
                    var encryptor = context.RequestServices.GetService(encryptorType);
                    
                    if (encryptor != null)
                {
                    try
                    {
                        // IConnectionStringEncryptor.Encrypt() 메서드 호출
                        var encryptMethod = encryptor.GetType().GetMethod("Encrypt");
                        if (encryptMethod != null)
                        {
                            var encrypted = encryptMethod.Invoke(encryptor, new[] { connection.ConnectionString }) as string;
                            if (!string.IsNullOrEmpty(encrypted))
                            {
                                connection.ConnectionString = encrypted;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        // 암호화 실패 시 경고만 하고 계속 진행
                        Console.WriteLine($"[CoreDALSettingsUI] Encryption failed: {ex.Message}");
                    }
                    }
                }
            }

            await _settingsService.UpsertConnectionAsync(connection);
            
            await context.Response.WriteAsJsonAsync(new ApiResponse
            {
                Success = true,
                Data = connection
            }, _jsonOptions);
        }

        /// <summary>
        /// 연결 삭제
        /// </summary>
        private async Task DeleteConnection(HttpContext context, string name)
        {
            if (_options.ReadOnlyMode)
            {
                context.Response.StatusCode = 403;
                await context.Response.WriteAsJsonAsync(new ApiResponse
                {
                    Success = false,
                    Error = "읽기 전용 모드입니다."
                }, _jsonOptions);
                return;
            }

            await _settingsService.DeleteConnectionAsync(name);
            
            await context.Response.WriteAsJsonAsync(new ApiResponse
            {
                Success = true
            }, _jsonOptions);
        }

        /// <summary>
        /// 연결 테스트
        /// </summary>
        private async Task TestConnection(HttpContext context)
        {
            var connection = await context.Request.ReadFromJsonAsync<ConnectionConfig>(_jsonOptions);
            if (connection == null)
            {
                context.Response.StatusCode = 400;
                return;
            }

            var (success, error) = await TestConnectionInternal(connection);
            
            await context.Response.WriteAsJsonAsync(new ApiResponse
            {
                Success = success,
                Error = error,
                Data = new { tested = true, connectionName = connection.Name }
            }, _jsonOptions);
        }

        /// <summary>
        /// 저장된 연결 이름으로 테스트 (마스킹 안 된 실제 비밀번호 사용)
        /// </summary>
        private async Task TestConnectionByName(HttpContext context, string name)
        {
            var settings = await _settingsService.ReadAsync();
            var connection = settings?.Connections?.FirstOrDefault(c => c.Name == name);
            
            if (connection == null)
            {
                context.Response.StatusCode = 404;
                await context.Response.WriteAsJsonAsync(new ApiResponse
                {
                    Success = false,
                    Error = $"연결 '{name}'을(를) 찾을 수 없습니다."
                }, _jsonOptions);
                return;
            }

            if (_options.EnableConnectionStringEncryption)
            {
                var encryptorType = typeof(global::CoreDAL.Security.IConnectionStringProtector);
                if (encryptorType != null)
                {
                    var encryptor = context.RequestServices.GetService(encryptorType);
                    if (encryptor != null)
                    {
                        var decryptMethod = encryptor.GetType().GetMethod("Decrypt");
                        if (decryptMethod != null)
                        {
                            try
                            {
                                var decrypted = decryptMethod.Invoke(encryptor, new[] { connection.ConnectionString }) as string;
                                if (!string.IsNullOrEmpty(decrypted))
                                {
                                    connection.ConnectionString = decrypted;
                                }
                            }
                            catch
                            {
                            }
                        }
                    }
                }
            }

            var (success, error) = await TestConnectionInternal(connection);
            
            await context.Response.WriteAsJsonAsync(new ApiResponse
            {
                Success = success,
                Error = error,
                Data = new { tested = true, connectionName = name }
            }, _jsonOptions);
        }

        /// <summary>
        /// 옵션 조회
        /// </summary>
        private async Task GetOptions(HttpContext context)
        {
            var settings = await _settingsService.ReadAsync();
            
            await context.Response.WriteAsJsonAsync(new ApiResponse
            {
                Success = true,
                Data = new
                {
                    ReadOnlyMode = _options.ReadOnlyMode,
                    LocalHostOnly = _options.LocalHostOnly,
                    MaskPasswordInDisplay = _options.MaskPasswordInDisplay,
                    Settings = settings
                }
            }, _jsonOptions);
        }

        /// <summary>
        /// 실제 연결 테스트
        /// </summary>
        private async Task<(bool success, string? error)> TestConnectionInternal(ConnectionConfig config)
        {
            IDbConnection? conn = null;
            try
            {
                var factory = new DbConnectionFactory(config);
                conn = factory.CreateConnection();
                
                if (conn is DbConnection dbConn)
                {
                    await dbConn.OpenAsync();
                    
                    // 간단한 쿼리로 검증
                    using var cmd = conn.CreateCommand();
                    cmd.CommandText = config.DatabaseType switch
                    {
                        CoreDAL.DataAccess.Enums.DatabaseType.SqlServer => "SELECT 1",
                        CoreDAL.DataAccess.Enums.DatabaseType.Oracle => "SELECT 1 FROM DUAL",
                        _ => "SELECT 1"
                    };
                    cmd.CommandTimeout = 5;
                    
                    var result = cmd.ExecuteScalar();
                    return (true, null);
                }
                
                return (false, "연결 객체를 생성할 수 없습니다.");
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
            finally
            {
                conn?.Dispose();
            }
        }

        /// <summary>
        /// 로컬 요청인지 확인
        /// </summary>
        private bool IsLocalRequest(HttpContext context)
        {
            var remoteIp = context.Connection.RemoteIpAddress;
            if (remoteIp == null)
                return false;

            // Loopback 체크
            if (IPAddress.IsLoopback(remoteIp))
                return true;

            // 로컬 IP와 원격 IP가 동일한 경우
            var localIp = context.Connection.LocalIpAddress;
            if (localIp != null && remoteIp.Equals(localIp))
                return true;

            // IPv4-mapped IPv6 주소 처리
            if (remoteIp.IsIPv4MappedToIPv6)
            {
                var ipv4 = remoteIp.MapToIPv4();
                if (IPAddress.IsLoopback(ipv4))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Connection String에서 비밀번호 마스킹
        /// </summary>
        private string MaskPassword(string connectionString)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                return connectionString;

            // Password=xxx; 또는 Pwd=xxx; 패턴을 마스킹
            return Regex.Replace(
                connectionString,
                @"(Password|Pwd)\s*=\s*[^;]+",
                "$1=******",
                RegexOptions.IgnoreCase);
        }

        /// <summary>
        /// 접근 거부 응답
        /// </summary>
        private async Task WriteAccessDeniedResponse(HttpContext context)
        {
            context.Response.StatusCode = 403;
            context.Response.ContentType = "text/html; charset=utf-8";

            var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "Unknown";
            var html = $@"
<!DOCTYPE html>
<html lang='ko'>
<head>
    <meta charset='UTF-8'>
    <title>접근 거부</title>
    <style>
        body {{
            font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif;
            display: flex;
            justify-content: center;
            align-items: center;
            height: 100vh;
            margin: 0;
            background: #f5f5f5;
        }}
        .container {{
            text-align: center;
            padding: 40px;
            background: white;
            border-radius: 8px;
            box-shadow: 0 2px 10px rgba(0,0,0,0.1);
            max-width: 500px;
        }}
        h1 {{ color: #e74c3c; margin-bottom: 10px; font-size: 48px; }}
        p {{ color: #666; margin: 10px 0; }}
        .ip {{ font-family: monospace; background: #eee; padding: 2px 8px; border-radius: 3px; }}
    </style>
</head>
<body>
    <div class='container'>
        <h1>🚫</h1>
        <h2>접근 거부</h2>
        <p>CoreDALSettingsUI는 <strong>localhost (127.0.0.1)</strong>에서만 접근할 수 있습니다.</p>
        <p>현재 접속 IP: <span class='ip'>{clientIp}</span></p>
    </div>
</body>
</html>";

            await context.Response.WriteAsync(html);
        }
    }
}
