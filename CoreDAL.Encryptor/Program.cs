using CoreDAL.Security;
using CoreDAL.Security.Options;

// ┌─────────────────────────────────────────────────────────────┐
// │  CoreDAL.Encryptor — 연결 문자열 암호화 CLI 도구             │
// │                                                             │
// │  사용법:                                                    │
// │    대화형  : dotnet run                                     │
// │    인수    : dotnet run -- --key KEY --cs "CS"              │
// │    파이프  : echo "CS" | dotnet run -- --key KEY            │
// │    도구    : coredal-encrypt --key KEY --cs "CS"            │
// └─────────────────────────────────────────────────────────────┘

const int ExitSuccess = 0;
const int ExitError   = 1;

PrintBanner();

// ── 1. 명령행 인수 파싱 ───────────────────────────────────────
var argMap = ParseArgs(args);

if (argMap.ContainsKey("--help") || argMap.ContainsKey("-h"))
{
    PrintHelp();
    return ExitSuccess;
}

// ── 2. 암호화 키 획득 ─────────────────────────────────────────
// 우선순위: --key 인수 > 환경 변수 > 대화형 마스킹 입력
string? key = argMap.GetValueOrDefault("--key")
    ?? Environment.GetEnvironmentVariable("COREDAL_ENCRYPTION_KEY");

if (string.IsNullOrWhiteSpace(key))
{
    Console.Write("암호화 키 입력 (CoreDAL.Security:encryptionKey): ");
    key = ReadMasked();
    Console.WriteLine();
}

if (string.IsNullOrWhiteSpace(key))
{
    PrintError("암호화 키가 입력되지 않았습니다.");
    return ExitError;
}

if (key.Length < 16)
{
    PrintError($"암호화 키는 최소 16자 이상이어야 합니다. (현재: {key.Length}자)");
    return ExitError;
}

// ── 3. 연결 문자열 획득 ───────────────────────────────────────
// 우선순위: --cs 인수 > stdin 파이프 > 대화형 마스킹 입력
string? connectionString = argMap.GetValueOrDefault("--cs");

if (string.IsNullOrWhiteSpace(connectionString))
{
    if (Console.IsInputRedirected)
    {
        connectionString = Console.ReadLine()?.Trim();
    }
    else
    {
        Console.Write("연결 문자열 입력 (평문): ");
        connectionString = ReadMasked();
        Console.WriteLine();
    }
}

if (string.IsNullOrWhiteSpace(connectionString))
{
    PrintError("연결 문자열이 입력되지 않았습니다.");
    return ExitError;
}

// ── 4. 이미 암호화된 값 검사 ─────────────────────────────────
if (connectionString.StartsWith("ENC:", StringComparison.Ordinal))
{
    Console.ForegroundColor = ConsoleColor.Yellow;
    Console.WriteLine("[경고] 입력값이 이미 ENC: 접두사를 포함하고 있습니다.");
    Console.WriteLine("       이미 암호화된 값이거나 잘못된 입력일 수 있습니다.");
    Console.ResetColor();
    Console.WriteLine();

    Console.Write("계속 암호화하시겠습니까? (y/N): ");
    var confirm = Console.ReadLine()?.Trim().ToLower();
    if (confirm != "y")
    {
        Console.WriteLine("취소되었습니다.");
        return ExitSuccess;
    }
}

// ── 5. 암호화 수행 ────────────────────────────────────────────
try
{
    var options   = new CoreDALSecurityOptions { EncryptionKey = key };
    var protector = new AesConnectionStringProtector(options);

    var encrypted = protector.Encrypt(connectionString);

    // ── 6. 결과 출력 ──────────────────────────────────────────
    Console.ForegroundColor = ConsoleColor.Cyan;
    Console.WriteLine("─── 암호화 결과 (appsettings.json에 붙여넣기) ───");
    Console.ResetColor();
    Console.WriteLine(encrypted);
    Console.WriteLine();

    // ── 7. 즉시 검증 (복호화 후 원본 비교) ───────────────────
    var verified = protector.Decrypt(encrypted);
    var isValid  = verified == connectionString;

    if (isValid)
    {
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine("검증: 성공 — 복호화 결과가 원본과 일치합니다.");
    }
    else
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine("검증: 실패 — 복호화 결과가 원본과 다릅니다. 키를 확인하세요.");
    }
    Console.ResetColor();

    // ── 8. appsettings.json 반영 안내 ────────────────────────
    Console.WriteLine();
    Console.ForegroundColor = ConsoleColor.DarkGray;
    Console.WriteLine("appsettings.json 적용 예시:");
    Console.WriteLine("""
  "CoreDAL": {
    "connections": [
      {
        "name": "DB이름",
        "connectionString": "<위 결과값 붙여넣기>",
        "databaseType": "SqlServer"
      }
    ]
  },
  "CoreDAL.Security": {
    "encryptionKey": "<암호화에 사용한 키>"
  }
""");
    Console.ResetColor();

    return isValid ? ExitSuccess : ExitError;
}
catch (InvalidOperationException ex)
{
    PrintError($"암호화 실패: {ex.Message}");
    return ExitError;
}
catch (Exception ex)
{
    PrintError($"예기치 않은 오류: {ex.Message}");
    return ExitError;
}

// ── 헬퍼 메서드 ──────────────────────────────────────────────

static void PrintBanner()
{
    Console.ForegroundColor = ConsoleColor.Cyan;
    Console.WriteLine("CoreDAL.Encryptor v1.0.1 — 연결 문자열 암호화 도구");
    Console.ResetColor();
    Console.WriteLine();
}

static void PrintHelp()
{
    Console.WriteLine("사용법:");
    Console.WriteLine("  대화형 모드    : coredal-encrypt");
    Console.WriteLine("  인수 모드      : coredal-encrypt --key KEY --cs \"연결문자열\"");
    Console.WriteLine("  환경 변수 + 파이프: echo \"연결문자열\" | COREDAL_ENCRYPTION_KEY=KEY coredal-encrypt");
    Console.WriteLine();
    Console.WriteLine("옵션:");
    Console.WriteLine("  --key KEY    암호화 키 (최소 16자, 없으면 마스킹 입력 또는 환경변수 사용)");
    Console.WriteLine("  --cs  CS     암호화할 연결 문자열 (없으면 마스킹 입력 또는 stdin 사용)");
    Console.WriteLine("  --help, -h   이 도움말 표시");
    Console.WriteLine();
    Console.WriteLine("환경 변수:");
    Console.WriteLine("  COREDAL_ENCRYPTION_KEY   --key 인수가 없을 때 대신 사용됩니다.");
}

static void PrintError(string message)
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.Error.WriteLine($"[오류] {message}");
    Console.ResetColor();
}

/// <summary>
/// 입력 문자를 '*'로 마스킹하여 읽습니다. (터미널 히스토리 노출 방지)
/// </summary>
static string ReadMasked()
{
    var sb = new System.Text.StringBuilder();
    while (true)
    {
        var key = Console.ReadKey(intercept: true);
        if (key.Key == ConsoleKey.Enter)
            break;
        if (key.Key == ConsoleKey.Backspace)
        {
            if (sb.Length > 0)
            {
                sb.Remove(sb.Length - 1, 1);
                Console.Write("\b \b");
            }
        }
        else if (key.KeyChar != '\0')
        {
            sb.Append(key.KeyChar);
            Console.Write('*');
        }
    }
    return sb.ToString();
}

/// <summary>
/// "key=value" 또는 "--key value" 형태의 인수를 Dictionary로 파싱합니다.
/// </summary>
static Dictionary<string, string> ParseArgs(string[] arguments)
{
    var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (int i = 0; i < arguments.Length; i++)
    {
        var current = arguments[i];
        if (current.StartsWith("--") || current.StartsWith("-"))
        {
            // "--key=value" 형태
            var eqIdx = current.IndexOf('=');
            if (eqIdx > 0)
            {
                result[current[..eqIdx]] = current[(eqIdx + 1)..];
            }
            // "--key value" 형태
            else if (i + 1 < arguments.Length && !arguments[i + 1].StartsWith("-"))
            {
                result[current] = arguments[i + 1];
                i++;
            }
            else
            {
                // 플래그 (--help 등)
                result[current] = "true";
            }
        }
    }
    return result;
}
