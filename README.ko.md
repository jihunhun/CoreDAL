# CoreDAL

.NET 8.0 애플리케이션을 위한 통합 데이터 접근 패키지입니다.  
Dapper 기반 저장 프로시저 실행, 연결 문자열 암호화, 웹 기반 설정 UI를 하나의 생태계로 제공합니다.

## 패키지 구성

| 패키지 | 설명 |
|--------|------|
| `CoreDAL` | 저장 프로시저 실행(`DataAccess`) + 연결 문자열 암호화(`Security`) |
| `CoreDAL.SettingsUI` | 브라우저에서 DB 연결을 관리하는 웹 UI 미들웨어 |
| `CoreDAL.Encryptor` | 연결 문자열 암호화 전용 CLI 도구 (WPF·서비스·CI/CD용) |

---

## 설치

```bash
dotnet add package CoreDAL
dotnet add package CoreDAL.SettingsUI   # 웹 UI가 필요한 경우
```

로컬 피드를 사용하는 경우 `nuget.config`에 피드를 등록하세요.

```xml
<configuration>
  <packageSources>
    <add key="LocalNuget" value="/path/to/LocalNuget" />
  </packageSources>
</configuration>
```

---

## 빠른 시작

### 1. Program.cs — 한 줄 등록

```csharp
// Program.cs
var builder = WebApplication.CreateBuilder(args);

// CoreDAL 전체 등록 (DB 연결 + 연결 문자열 복호화)
builder.Services.AddCoreDAL(builder.Configuration);

// (선택) 환경 변수에서 암호화 키 읽기
// builder.Services.AddCoreDALFromEnvironment(builder.Configuration, "COREDAL_ENCRYPTION_KEY");

var app = builder.Build();

// (선택) Settings UI 미들웨어 등록
app.UseCoreDALSettingsUI();
```

### 2. appsettings.json

```json
{
  "CoreDAL": {
    "defaultCommandTimeout": 30,
    "enableQueryLogging": false,
    "enablePerformanceLogging": false,
    "enableMetadataCache": true,
    "cacheExpirationMinutes": 60,
    "connections": [
      {
        "name": "MSSQL",
        "connectionString": "ENC:IV_Base64==:EncryptedData_Base64==",
        "databaseType": "SqlServer"
      },
      {
        "name": "Oracle",
        "connectionString": "Data Source=//localhost:1521/ORCL;User Id=user;Password=pass;",
        "databaseType": "Oracle"
      }
    ]
  },
  "CoreDAL.Security": {
    "encryptionKey": "your-encryption-key-min-16-chars"
  }
}
```

> **암호화 키 보안 권장사항**: `encryptionKey`는 소스코드에 직접 넣지 말고 [User Secrets](https://learn.microsoft.com/dotnet/core/tools/dotnet-user-secrets) 또는 환경 변수를 사용하세요.

---

## DataAccess 사용법

### 파라미터 클래스 정의

`ProcedureParameter`를 상속받고 `[Procedure]` 어트리뷰트로 프로시저 이름을 지정합니다.

```csharp
using CoreDAL.DataAccess.Attributes;
using CoreDAL.DataAccess.Base;

[Procedure("usp_GetUser")]
public class GetUserParam : ProcedureParameter
{
    [ProcedureParam("@UserId")]
    public int UserId { get; set; }
}

[Procedure("usp_GetUsers")]
public class GetUsersParam : ProcedureParameter
{
    [ProcedureParam("@RoleId")]
    public int? RoleId { get; set; }
}
```

### 결과 모델 정의

```csharp
public class UserResult
{
    public int UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
```

### Repository에서 사용

`IProcedureExecutor`를 DI로 주입받아 사용합니다.

```csharp
using CoreDAL.DataAccess.Executors;

public class UserRepository
{
    private readonly IProcedureExecutor _executor;

    public UserRepository(IProcedureExecutor executor)
    {
        _executor = executor;
    }

    // 단건 조회
    public async Task<UserResult?> GetUserAsync(int userId)
    {
        var results = await _executor.ExecuteAsync<UserResult, GetUserParam>(
            new GetUserParam { UserId = userId }
        );
        return results.FirstOrDefault();
    }

    // 목록 조회
    public async Task<IEnumerable<UserResult>> GetUsersAsync(int? roleId = null)
    {
        return await _executor.ExecuteAsync<UserResult, GetUsersParam>(
            new GetUsersParam { RoleId = roleId }
        );
    }
}
```

### OUTPUT 파라미터가 있는 프로시저

```csharp
using CoreDAL.DataAccess.Attributes;
using CoreDAL.DataAccess.Base;

[Procedure("usp_InsertUser")]
public class InsertUserParam : ProcedureParameter
{
    [ProcedureParam("@Name")]
    public string Name { get; set; } = string.Empty;

    [ProcedureParam("@Email")]
    public string Email { get; set; } = string.Empty;

    [ProcedureOutput("@NewUserId")]
    public int? NewUserId { get; set; }
}
```

```csharp
// OUTPUT 파라미터 포함 실행
var response = await _executor.ExecuteWithOutputAsync<UserResult, InsertUserParam>(
    new InsertUserParam { Name = "홍길동", Email = "hong@example.com" }
);

int? newUserId = response.GetOutputValue<int>("@NewUserId");
```

### 페이징 프로시저

```csharp
[Procedure("usp_SearchUsers")]
public class SearchUsersParam : PagedProcedureParameter
{
    [ProcedureParam("@SearchText")]
    public string? SearchText { get; set; }
}
```

```csharp
var result = await _executor.ExecutePagedAsync<UserResult, SearchUsersParam>(
    new SearchUsersParam
    {
        SearchText = "홍",
        PageNumber = 1,
        PageSize = 20
    }
);

Console.WriteLine($"총 {result.TotalCount}건, {result.Items.Count()}건 반환");
```

### INSERT/UPDATE/DELETE (결과 없음)

```csharp
[Procedure("usp_DeleteUser")]
public class DeleteUserParam : ProcedureParameter
{
    [ProcedureParam("@UserId")]
    public int UserId { get; set; }
}
```

```csharp
int affectedRows = await _executor.ExecuteNonQueryAsync(
    new DeleteUserParam { UserId = 42 }
);
```

### 다중 결과셋

```csharp
var (users, roles) = await _executor.ExecuteMultipleAsync<UserResult, RoleResult, GetDashboardParam>(
    new GetDashboardParam()
);
```

### 모델 없이 Dictionary로 실행

```csharp
var dataTable = await _executor.ExecuteAsync(
    "usp_GetRawData",
    new Dictionary<string, object?> { ["@Filter"] = "active" }
);
```

---

## 다중 DB 연결

`appsettings.json`에 여러 연결을 등록할 수 있습니다.

```json
"CoreDAL": {
  "connections": [
    { "name": "Default", "connectionString": "...", "databaseType": "SqlServer" },
    { "name": "Oracle",  "connectionString": "...", "databaseType": "Oracle" }
  ]
}
```

- `IProcedureExecutor`는 이름이 `Default`인 연결(없으면 목록의 첫 번째 연결)을 사용합니다.
  `[Procedure]` 어트리뷰트로 연결을 선택하는 기능은 없습니다.
- 각 연결은 이름을 키로 `DbConnectionFactory`에 등록되므로, 다른 DB가 필요하면 키로 주입받습니다.

```csharp
public class OracleRepository
{
    private readonly DbConnectionFactory _oracle;

    public OracleRepository([FromKeyedServices("Oracle")] DbConnectionFactory oracle)
    {
        _oracle = oracle;
    }
}
```

---

## 연결 문자열 암호화 (CoreDAL.Security)

### ENC: 형식

`CoreDAL.Security`는 연결 문자열을 `ENC:IV_Base64:Data_Base64` 형식으로 암호화합니다.  
`IConnectionStringProtector.Decrypt()`는 `ENC:` 접두사가 없으면 평문을 그대로 반환하므로 기존 평문 연결 문자열도 즉시 호환됩니다.

```csharp
// ENC: 접두사 있는 경우 → 복호화
// ENC: 접두사 없는 경우 → 원본 반환 (평문 그대로 동작)
```

### 연결 문자열 직접 암호화

```csharp
using CoreDAL.Security;

public class SetupController : ControllerBase
{
    private readonly IConnectionStringProtector _protector;

    public SetupController(IConnectionStringProtector protector)
    {
        _protector = protector;
    }

    [HttpPost("encrypt")]
    public IActionResult Encrypt([FromBody] string plainText)
    {
        var encrypted = _protector.Encrypt(plainText);  // "ENC:IV==:Data=="
        return Ok(encrypted);
    }

    [HttpPost("decrypt")]
    public IActionResult Decrypt([FromBody] string maybeEncrypted)
    {
        var plain = _protector.Decrypt(maybeEncrypted);  // ENC: 없으면 원본 반환
        return Ok(plain);
    }
}
```

### Settings UI로 암호화

Settings UI에서 `EnableConnectionStringEncryption = true`로 설정하면 UI에서 입력한 연결 문자열이 저장 시 자동 암호화됩니다.

---

## Settings UI (CoreDAL.SettingsUI)

### 미들웨어 등록

```csharp
// Program.cs
app.UseCoreDALSettingsUI(options =>
{
    options.RoutePrefix = "private/setup";    // 접근 경로
    options.SettingsFilePath = "appsettings.json";
    options.LocalHostOnly = true;             // 로컬에서만 접근
    options.ReadOnlyMode = false;             // 운영 환경에선 true 권장
    options.EnableConnectionStringEncryption = true;  // 저장 시 자동 암호화
    options.MaskPasswordInDisplay = true;     // 화면 표시 시 Password 마스킹
});
```

브라우저에서 `http://localhost:{port}/private/setup/` 으로 접근하면 DB 연결 목록을 확인하고 수정할 수 있습니다.

### UI API 엔드포인트

| 메서드 | 경로 | 설명 |
|--------|------|------|
| GET | `/{prefix}/` | Settings UI HTML 페이지 |
| GET | `/{prefix}/api/connections` | 연결 목록 조회 |
| POST | `/{prefix}/api/connections` | 연결 추가/수정 |
| DELETE | `/{prefix}/api/connections/{name}` | 연결 삭제 |
| POST | `/{prefix}/api/connections/test` | 연결 문자열 즉시 테스트 |
| POST | `/{prefix}/api/connections/test/{name}` | 등록된 연결 테스트 |
| GET | `/{prefix}/api/options` | 현재 옵션 조회 |

### Settings UI 옵션

| 옵션 | 타입 | 기본값 | 설명 |
|------|------|--------|------|
| `RoutePrefix` | string | `"coredal-settings"` | UI 접근 경로 |
| `SettingsFilePath` | string | `"appsettings.json"` | 대상 설정 파일 경로 |
| `LocalHostOnly` | bool | `true` | 로컬(127.0.0.1, ::1)에서만 허용 |
| `ReadOnlyMode` | bool | `false` | true이면 수정/삭제 불가 |
| `Title` | string | `"CoreDAL Settings"` | UI 제목 |
| `EnableConnectionStringEncryption` | bool | `false` | 저장 시 연결 문자열 자동 암호화 |
| `MaskPasswordInDisplay` | bool | `true` | 화면 표시 시 Password=*** 마스킹 |

---

## 설정 옵션 전체 목록

### CoreDAL 섹션 (appsettings.json)

| 옵션 | 타입 | 기본값 | 설명 |
|------|------|--------|------|
| `defaultCommandTimeout` | int | `30` | 기본 명령 타임아웃 (초) |
| `enableQueryLogging` | bool | `false` | SQL 쿼리 로그 출력 |
| `enablePerformanceLogging` | bool | `false` | 성능(실행 시간) 로그 출력 |
| `enableMetadataCache` | bool | `true` | 리플렉션 메타데이터 캐싱 |
| `cacheExpirationMinutes` | int | `60` | 캐시 만료 시간 (분) |
| `connections[].name` | string | 필수 | 연결 식별 이름 |
| `connections[].connectionString` | string | 필수 | 연결 문자열 (평문 또는 `ENC:...`) |
| `connections[].databaseType` | string | `"SqlServer"` | `SqlServer` \| `Oracle` |
| `connections[].commandTimeout` | int | — | 연결별 타임아웃 (미설정 시 기본값 사용) |

### CoreDAL.Security 섹션

| 옵션 | 타입 | 기본값 | 설명 |
|------|------|--------|------|
| `encryptionKey` | string | 필수 | AES-256 키 (최소 16자) |
| `enableAutoEncryption` | bool | `false` | 시작 시 평문 자동 암호화 저장 |
| `connectionStringConfigPath` | string | — | 자동 암호화 대상 경로 (enableAutoEncryption 필요) |
| `appSettingsPath` | string | — | appsettings.json 경로 (기본: 실행 디렉토리) |

---

## ProcedureParam 어트리뷰트 레퍼런스

| 어트리뷰트 | 설명 |
|-----------|------|
| `[Procedure("이름")]` | 프로시저 이름 지정 (클래스에 적용) |
| `[Procedure("스키마", "이름")]` | 스키마 포함 지정 |
| `[ProcedureParam("@Param")]` | 입력 파라미터 |
| `[ProcedureOutput("@Param")]` | OUTPUT 파라미터 (실행 후 값이 채워짐) |
| `[ProcedureIgnore]` | DI에서 제외 (DB에 전달되지 않음) |

---

## CryptoManager와 함께 사용하기 (엔티티 암호화)

연결 문자열 암호화는 `CoreDAL.Security`가 담당합니다.  
DB에 저장되는 **개인정보 필드 암호화**가 필요하면 `CryptoManager`를 추가로 사용하세요.

```bash
dotnet add package CryptoManager
```

```csharp
// Program.cs
builder.Services.AddCryptoManager("entity-encryption-key");
builder.Services.AddCoreDAL(builder.Configuration);   // 연결 문자열 암호화
```

```csharp
using CryptoManager.Core.Attributes;
using CryptoManager.Data;
using CoreDAL.DataAccess.Executors;

// 엔티티 모델에 [Encrypted] 어트리뷰트 적용
public class UserModel
{
    public int UserId { get; set; }
    public string Name { get; set; } = string.Empty;

    [Encrypted]  // CryptoManager가 암복호화
    public string Email { get; set; } = string.Empty;

    [Encrypted]
    public string PhoneNumber { get; set; } = string.Empty;
}

// Repository에서 함께 사용
public class UserRepository
{
    private readonly IProcedureExecutor _executor;   // CoreDAL
    private readonly IDataEncryptor _encryptor;      // CryptoManager

    public UserRepository(IProcedureExecutor executor, IDataEncryptor encryptor)
    {
        _executor = executor;
        _encryptor = encryptor;
    }

    public async Task<UserModel?> GetUserAsync(int userId)
    {
        var results = await _executor.ExecuteAsync<UserModel, GetUserParam>(
            new GetUserParam { UserId = userId }
        );
        var user = results.FirstOrDefault();
        return user != null ? _encryptor.DecryptObject(user) : null;
    }
}
```

---

## 보안 고려사항

1. **암호화 키 관리**: `encryptionKey`를 소스코드나 Git에 직접 넣지 마세요.
   - 개발: [User Secrets](https://learn.microsoft.com/dotnet/core/tools/dotnet-user-secrets) 사용
   - 운영: 환경 변수(`COREDAL_ENCRYPTION_KEY`) 또는 Azure Key Vault / AWS Secrets Manager

2. **Settings UI 접근 제어**: `LocalHostOnly = true`(기본값)를 유지하거나 운영 환경에서는 `ReadOnlyMode = true`로 설정하세요.

3. **ENC: 호환성**: `CoreDAL.Security`의 암호화 알고리즘(AES-256-CBC, PKCS7, SHA256 키 파생)은 이전 버전의 `CryptoManager`의 연결 문자열 암호화와 동일하므로 기존 `ENC:...` 값을 그대로 사용할 수 있습니다.

4. **데이터베이스 컬럼 크기**: 암호화된 값은 원본보다 훨씬 길어집니다 (보통 2-3배). DB 스키마에서 충분한 컬럼 크기를 확보하세요.

---

## 알고리즘 세부사항

| 항목 | 값 |
|------|-----|
| 암호화 알고리즘 | AES-256-CBC |
| 패딩 | PKCS7 |
| 키 파생 | SHA256 |
| IV | 연산마다 랜덤 생성, 암호문에 포함 (`ENC:IV:Data`) |
| 라이브러리 | .NET BCL (`System.Security.Cryptography`) |

---

---

## 연결 문자열 암호화 도구 (CoreDAL.Encryptor)

ASP.NET Core 웹 서버가 없는 환경(WPF, Windows 서비스, 콘솔 앱, CI/CD)에서 연결 문자열을 암호화하는 CLI 도구입니다.  
Settings UI 대신 이 도구로 `ENC:...` 값을 생성한 뒤 `appsettings.json`에 붙여넣으세요.

### 설치 (dotnet tool)

로컬 피드에서 전역 도구로 설치합니다.

```bash
dotnet tool install -g CoreDAL.Encryptor --add-source /path/to/LocalNuget
```

또는 솔루션 내에서 직접 실행합니다.

```bash
dotnet run --project CoreDAL.Encryptor/CoreDAL.Encryptor.csproj
```

### 실행 모드

#### 모드 1: 대화형 (기본)

```
$ coredal-encrypt

CoreDAL.Encryptor v1.0.1 — 연결 문자열 암호화 도구

암호화 키 입력 (CoreDAL.Security:encryptionKey): ****************************
연결 문자열 입력 (평문): ************************************

─── 암호화 결과 (appsettings.json에 붙여넣기) ───
ENC:pWWb7N3EgM+coYV57pLgKw==:0f1VdEa+OpxpPIlNgebK...

검증: 성공 — 복호화 결과가 원본과 일치합니다.
```

키와 연결 문자열 모두 `*`로 마스킹되어 터미널 히스토리에 남지 않습니다.

#### 모드 2: 인수 전달 (스크립트/자동화)

```bash
coredal-encrypt --key "Sl4PRhqfOA7GYdXKOBmd0wtxC2RPwqnE" \
                --cs  "Server=192.168.1.10;Database=MyDB;User ID=sa;Password=1234;"
```

#### 모드 3: 환경 변수 + 파이프 (CI/CD)

```bash
# 환경 변수로 키 주입, stdin으로 연결 문자열 전달
echo "Server=192.168.1.10;Database=MyDB;..." | \
  COREDAL_ENCRYPTION_KEY="Sl4PRhqfOA7GYdXKOBmd0wtxC2RPwqnE" coredal-encrypt
```

### 키 입력 우선순위

```
--key 인수  >  환경 변수 COREDAL_ENCRYPTION_KEY  >  대화형 마스킹 입력
```

### 실행 결과를 appsettings.json에 반영

출력된 `ENC:...` 값을 복사해서 그대로 붙여넣으면 됩니다.

```json
{
  "CoreDAL": {
    "connections": [
      {
        "name": "MSSQL",
        "connectionString": "ENC:pWWb7N3EgM+coYV57pLgKw==:0f1VdEa+OpxpPIlN...",
        "databaseType": "SqlServer"
      }
    ]
  },
  "CoreDAL.Security": {
    "encryptionKey": "Sl4PRhqfOA7GYdXKOBmd0wtxC2RPwqnE"
  }
}
```

앱 시작 시 `AddCoreDAL()`이 `ENC:` 접두사를 감지하고 자동으로 복호화하여 사용합니다.

### 도움말

```bash
coredal-encrypt --help
```

---

## 라이선스

MIT License
