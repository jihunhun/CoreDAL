using CoreDAL.DataAccess.Enums;

namespace CoreDAL.DataAccess.Configuration
{
    /// <summary>
    /// 데이터베이스 연결 설정
    /// </summary>
    public class ConnectionConfig
    {
        /// <summary>
        /// 연결 이름 (여러 DB 사용시 식별자)
        /// </summary>
        public string Name { get; set; } = "Default";

        /// <summary>
        /// 연결 문자열
        /// </summary>
        public string ConnectionString { get; set; } = string.Empty;

        /// <summary>
        /// 데이터베이스 타입
        /// </summary>
        public DatabaseType DatabaseType { get; set; } = DatabaseType.SqlServer;

        /// <summary>
        /// 기본 명령 타임아웃 (초)
        /// </summary>
        public int? CommandTimeout { get; set; }

        /// <summary>
        /// 연결 풀링 사용 여부
        /// </summary>
        public bool UseConnectionPooling { get; set; } = true;
    }
}
