using System.Collections.Generic;
using CoreDAL.DataAccess.Configuration;

namespace CoreDAL.SettingsUI.Models
{
    /// <summary>
    /// appsettings.json의 CoreDAL 섹션 모델
    /// </summary>
    public class CoreDALSettings
    {
        /// <summary>
        /// 기본 명령 타임아웃 (초)
        /// </summary>
        public int DefaultCommandTimeout { get; set; } = 30;

        /// <summary>
        /// 쿼리 로깅 활성화
        /// </summary>
        public bool EnableQueryLogging { get; set; } = false;

        /// <summary>
        /// 성능 로깅 활성화
        /// </summary>
        public bool EnablePerformanceLogging { get; set; } = false;

        /// <summary>
        /// 메타데이터 캐싱 활성화
        /// </summary>
        public bool EnableMetadataCache { get; set; } = true;

        /// <summary>
        /// 캐시 만료 시간 (분)
        /// </summary>
        public int CacheExpirationMinutes { get; set; } = 60;

        /// <summary>
        /// 네이밍 규칙
        /// </summary>
        public ProcedureNamingConvention? NamingConvention { get; set; }

        /// <summary>
        /// 데이터베이스 연결 설정 목록
        /// </summary>
        public List<ConnectionConfig> Connections { get; set; } = new();
    }

    /// <summary>
    /// API 응답 공통 모델
    /// </summary>
    public class ApiResponse
    {
        public bool Success { get; set; }
        public string? Error { get; set; }
        public object? Data { get; set; }
    }
}
