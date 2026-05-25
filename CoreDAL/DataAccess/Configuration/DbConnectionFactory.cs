using System;
using System.Data;
using System.Data.SqlClient;
using Oracle.ManagedDataAccess.Client;
using CoreDAL.DataAccess.Enums;

namespace CoreDAL.DataAccess.Configuration
{
    /// <summary>
    /// 데이터베이스 연결 팩토리
    /// 데이터베이스 타입에 따라 적절한 IDbConnection 생성
    /// </summary>
    public class DbConnectionFactory
    {
        private readonly ConnectionConfig _config;

        public DbConnectionFactory(ConnectionConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));

            if (string.IsNullOrWhiteSpace(_config.ConnectionString))
                throw new ArgumentException("Connection string cannot be null or empty", nameof(config));
        }

        /// <summary>
        /// 간편 생성자
        /// </summary>
        public DbConnectionFactory(string connectionString, DatabaseType databaseType)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new ArgumentException("Connection string cannot be null or empty", nameof(connectionString));

            _config = new ConnectionConfig
            {
                ConnectionString = connectionString,
                DatabaseType = databaseType
            };
        }

        /// <summary>
        /// 데이터베이스 연결 생성
        /// </summary>
        public IDbConnection CreateConnection()
        {
            return _config.DatabaseType switch
            {
                DatabaseType.SqlServer => CreateSqlServerConnection(),
                DatabaseType.Oracle => CreateOracleConnection(),
                _ => throw new NotSupportedException($"Database type '{_config.DatabaseType}' is not supported")
            };
        }

        /// <summary>
        /// 연결 열기 및 반환
        /// </summary>
        public IDbConnection CreateAndOpenConnection()
        {
            var connection = CreateConnection();
            if (connection.State != ConnectionState.Open)
            {
                connection.Open();
            }
            return connection;
        }

        /// <summary>
        /// SQL Server 연결 생성
        /// </summary>
        private IDbConnection CreateSqlServerConnection()
        {
            return new SqlConnection(_config.ConnectionString);
        }

        /// <summary>
        /// Oracle 연결 생성
        /// </summary>
        private IDbConnection CreateOracleConnection()
        {
            return new OracleConnection(_config.ConnectionString);
        }

        /// <summary>
        /// 연결 설정 정보
        /// </summary>
        public ConnectionConfig Config => _config;

        /// <summary>
        /// 데이터베이스 타입
        /// </summary>
        public DatabaseType DatabaseType => _config.DatabaseType;
    }
}
