using System.Collections.Generic;
using CoreDAL.DataAccess.Enums;

namespace CoreDAL.DataAccess.Configuration
{
    /// <summary>
    /// 프로시저 실행 옵션
    /// </summary>
    public class ProcedureOptions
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
        public ProcedureNamingConvention NamingConvention { get; set; } = new();

        /// <summary>
        /// 데이터베이스 연결 설정 목록
        /// </summary>
        internal Dictionary<string, ConnectionConfig> Connections { get; set; } = new();

        /// <summary>
        /// 데이터베이스 연결 추가
        /// </summary>
        public void AddConnection(string name, string connectionString, DatabaseType databaseType)
        {
            Connections[name] = new ConnectionConfig
            {
                Name = name,
                ConnectionString = connectionString,
                DatabaseType = databaseType,
                CommandTimeout = DefaultCommandTimeout
            };
        }

        /// <summary>
        /// 기본 연결 설정
        /// </summary>
        public void SetDefaultConnection(string connectionString, DatabaseType databaseType)
        {
            AddConnection("Default", connectionString, databaseType);
        }
    }
}
