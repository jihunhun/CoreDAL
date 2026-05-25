using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using CoreDAL.DataAccess.Configuration;
using CoreDAL.SettingsUI.Models;

namespace CoreDAL.SettingsUI.Services
{
    /// <summary>
    /// appsettings.json 파일 읽기/쓰기 서비스
    /// </summary>
    public class SettingsFileService
    {
        private readonly string _filePath;
        private readonly JsonSerializerOptions _jsonOptions;
        private readonly SemaphoreSlim _fileLock = new(1, 1);

        public SettingsFileService(string filePath)
        {
            _filePath = filePath ?? throw new ArgumentNullException(nameof(filePath));
            _jsonOptions = new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                PropertyNameCaseInsensitive = true,
                // Enum은 PascalCase로 저장 (appsettings.json 표준)
                Converters = { new JsonStringEnumConverter(null) }
            };
        }

        /// <summary>
        /// CoreDAL 설정 읽기 (appsettings.json의 "CoreDAL" 섹션)
        /// </summary>
        public async Task<CoreDALSettings?> ReadAsync()
        {
            await _fileLock.WaitAsync();
            try
            {
                if (!File.Exists(_filePath))
                    return null;

                var json = await File.ReadAllTextAsync(_filePath);
                var root = JsonSerializer.Deserialize<JsonElement>(json, _jsonOptions);

                if (root.TryGetProperty("CoreDAL", out var section))
                {
                    return JsonSerializer.Deserialize<CoreDALSettings>(
                        section.GetRawText(), _jsonOptions);
                }

                return null;
            }
            finally
            {
                _fileLock.Release();
            }
        }

        /// <summary>
        /// CoreDAL 설정 저장 (appsettings.json의 "CoreDAL" 섹션)
        /// </summary>
        public async Task SaveAsync(CoreDALSettings settings)
        {
            await _fileLock.WaitAsync();
            try
            {
                Dictionary<string, JsonElement> root;

                if (File.Exists(_filePath))
                {
                    var json = await File.ReadAllTextAsync(_filePath);
                    root = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json, _jsonOptions)
                        ?? new Dictionary<string, JsonElement>();
                }
                else
                {
                    root = new Dictionary<string, JsonElement>();
                }

                var settingsJson = JsonSerializer.SerializeToElement(settings, _jsonOptions);
                root["CoreDAL"] = settingsJson;

                var newJson = JsonSerializer.Serialize(root, _jsonOptions);
                await File.WriteAllTextAsync(_filePath, newJson);
            }
            finally
            {
                _fileLock.Release();
            }
        }

        /// <summary>
        /// 연결 추가 또는 수정
        /// </summary>
        public async Task UpsertConnectionAsync(ConnectionConfig connection)
        {
            var settings = await ReadAsync() ?? new CoreDALSettings();
            settings.Connections ??= new List<ConnectionConfig>();

            var existing = settings.Connections.FirstOrDefault(c => c.Name == connection.Name);
            if (existing != null)
            {
                settings.Connections.Remove(existing);
            }

            settings.Connections.Add(connection);
            await SaveAsync(settings);
        }

        /// <summary>
        /// 연결 삭제
        /// </summary>
        public async Task DeleteConnectionAsync(string name)
        {
            var settings = await ReadAsync();
            if (settings?.Connections == null)
                return;

            var removed = settings.Connections.RemoveAll(c => c.Name == name);
            if (removed > 0)
            {
                await SaveAsync(settings);
            }
        }

        /// <summary>
        /// 특정 연결 조회
        /// </summary>
        public async Task<ConnectionConfig?> GetConnectionAsync(string name)
        {
            var settings = await ReadAsync();
            return settings?.Connections?.FirstOrDefault(c => c.Name == name);
        }
    }
}
