using System.Text.Json;
using System.Text.Json.Nodes;

namespace CoreDAL.Security;

/// <summary>
/// appsettings.json 파일에 암호화된 연결 문자열을 쓰는 유틸리티
/// EnableAutoEncryption 기능에서 내부적으로 사용됩니다.
/// </summary>
public class AppSettingsJsonWriter
{
    private readonly string _appSettingsPath;

    public AppSettingsJsonWriter(string? appSettingsPath = null)
    {
        _appSettingsPath = appSettingsPath
            ?? Path.Combine(AppContext.BaseDirectory, "appsettings.json");
    }

    /// <summary>
    /// appsettings.json의 특정 경로에 있는 값을 암호화된 값으로 교체합니다.
    /// </summary>
    /// <param name="configPath">콜론으로 구분된 JSON 경로 (예: "CoreDAL:connections:0:connectionString")</param>
    /// <param name="encryptedValue">저장할 암호화된 값</param>
    public void WriteEncryptedValue(string configPath, string encryptedValue)
    {
        if (string.IsNullOrWhiteSpace(configPath))
            throw new ArgumentNullException(nameof(configPath));
        if (string.IsNullOrWhiteSpace(encryptedValue))
            throw new ArgumentNullException(nameof(encryptedValue));

        if (!File.Exists(_appSettingsPath))
            throw new FileNotFoundException($"appsettings.json not found at: {_appSettingsPath}");

        var json = File.ReadAllText(_appSettingsPath);
        var root = JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip })
            ?? throw new InvalidOperationException("Failed to parse appsettings.json");

        var keys = configPath.Split(':');
        JsonNode? current = root;

        for (int i = 0; i < keys.Length - 1; i++)
        {
            if (current is JsonObject obj)
                current = obj[keys[i]];
            else if (current is JsonArray arr && int.TryParse(keys[i], out var idx))
                current = arr[idx];
            else
                throw new KeyNotFoundException($"Path '{string.Join(":", keys[..(i + 1)])}' not found in appsettings.json");
        }

        var lastKey = keys[^1];
        if (current is JsonObject finalObj)
        {
            finalObj[lastKey] = encryptedValue;
        }
        else
        {
            throw new KeyNotFoundException($"Parent path of '{configPath}' not found in appsettings.json");
        }

        var options = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(_appSettingsPath, root.ToJsonString(options));
    }

    /// <summary>
    /// appsettings.json의 특정 경로 값을 읽어옵니다.
    /// </summary>
    public string? ReadValue(string configPath)
    {
        if (string.IsNullOrWhiteSpace(configPath))
            throw new ArgumentNullException(nameof(configPath));

        if (!File.Exists(_appSettingsPath))
            return null;

        var json = File.ReadAllText(_appSettingsPath);
        var root = JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });

        var keys = configPath.Split(':');
        JsonNode? current = root;

        foreach (var key in keys)
        {
            if (current is JsonObject obj)
                current = obj[key];
            else if (current is JsonArray arr && int.TryParse(key, out var idx))
                current = arr[idx];
            else
                return null;
        }

        return current?.GetValue<string>();
    }
}
