using System;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using CoreDAL.DataAccess.Configuration;
using CoreDAL.DataAccess.Converters;
using CoreDAL.DataAccess.Enums;
using CoreDAL.DataAccess.Executors;
using CoreDAL.DataAccess.Executors.Internal;
using CoreDAL.DataAccess.Registry;

namespace CoreDAL
{
    /// <summary>
    /// DataAccess 계층 DI 등록 확장 메서드
    /// </summary>
    public static class DataAccessServiceCollectionExtensions
    {
        /// <summary>
        /// 단일 데이터베이스 연결 등록
        /// </summary>
        public static IServiceCollection AddDapperProcedures(
            this IServiceCollection services,
            string connectionString,
            DatabaseType databaseType,
            Action<ProcedureOptions>? configureOptions = null)
        {
            if (services == null)
                throw new ArgumentNullException(nameof(services));
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new ArgumentException("Connection string cannot be null or empty", nameof(connectionString));

            var options = new ProcedureOptions();
            options.SetDefaultConnection(connectionString, databaseType);
            configureOptions?.Invoke(options);

            return RegisterDataAccessServices(services, options);
        }

        /// <summary>
        /// 다중 데이터베이스 연결 등록
        /// </summary>
        public static IServiceCollection AddDapperProcedures(
            this IServiceCollection services,
            Action<ProcedureOptions> configureOptions)
        {
            if (services == null)
                throw new ArgumentNullException(nameof(services));
            if (configureOptions == null)
                throw new ArgumentNullException(nameof(configureOptions));

            var options = new ProcedureOptions();
            configureOptions(options);

            if (options.Connections.Count == 0)
            {
                throw new InvalidOperationException(
                    "At least one database connection must be configured. Use AddConnection() in the configuration action.");
            }

            return RegisterDataAccessServices(services, options);
        }

        /// <summary>
        /// 다중 데이터베이스 연결 등록 (IServiceProvider 팩토리 오버로드)
        /// BuildServiceProvider() 없이 DI 컨테이너 내에서 의존성 해석 가능
        /// </summary>
        public static IServiceCollection AddDapperProcedures(
            this IServiceCollection services,
            Action<IServiceProvider, ProcedureOptions> configureOptions)
        {
            if (services == null)
                throw new ArgumentNullException(nameof(services));
            if (configureOptions == null)
                throw new ArgumentNullException(nameof(configureOptions));

            services.AddSingleton(sp =>
            {
                var options = new ProcedureOptions();
                configureOptions(sp, options);

                if (options.Connections.Count == 0)
                {
                    throw new InvalidOperationException(
                        "At least one database connection must be configured. Use AddConnection() in the configuration action.");
                }

                return options;
            });

            RegisterDataAccessServicesFromSingleton(services);

            return services;
        }

        /// <summary>
        /// 어셈블리에서 프로시저 파라미터 자동 등록
        /// </summary>
        public static IServiceCollection RegisterProceduresFromAssembly(
            this IServiceCollection services,
            Assembly assembly)
        {
            if (services == null)
                throw new ArgumentNullException(nameof(services));
            if (assembly == null)
                throw new ArgumentNullException(nameof(assembly));

            return services;
        }

        /// <summary>
        /// 현재 실행 어셈블리에서 프로시저 파라미터 자동 등록
        /// </summary>
        public static IServiceCollection RegisterProceduresFromCallingAssembly(
            this IServiceCollection services)
        {
            return RegisterProceduresFromAssembly(services, Assembly.GetCallingAssembly());
        }

        /// <summary>
        /// 특정 타입이 포함된 어셈블리에서 프로시저 파라미터 자동 등록
        /// </summary>
        public static IServiceCollection RegisterProceduresFromAssemblyContaining<T>(
            this IServiceCollection services)
        {
            return RegisterProceduresFromAssembly(services, typeof(T).Assembly);
        }

        internal static IServiceCollection RegisterDataAccessServices(
            IServiceCollection services,
            ProcedureOptions options)
        {
            services.AddSingleton(options);
            services.AddSingleton(options.NamingConvention);

            if (options.Connections.TryGetValue("Default", out var defaultConfig))
            {
                services.AddSingleton(sp => new DbConnectionFactory(defaultConfig));
            }
            else
            {
                var firstConnection = GetFirstConnection(options);
                services.AddSingleton(sp => new DbConnectionFactory(firstConnection));
            }

            foreach (var connection in options.Connections)
            {
                var config = connection.Value;
                services.AddKeyedSingleton(connection.Key, (sp, key) => new DbConnectionFactory(config));
            }

            services.AddSingleton<ProcedureRegistry>();

            services.AddSingleton(sp =>
            {
                var registry = sp.GetRequiredService<ProcedureRegistry>();
                var defConn = options.Connections.TryGetValue("Default", out var cfg)
                    ? cfg : GetFirstConnection(options);
                return new DynamicProcedureBuilder(registry, defConn.DatabaseType);
            });

            services.AddSingleton(sp =>
            {
                var defConn = options.Connections.TryGetValue("Default", out var cfg)
                    ? cfg : GetFirstConnection(options);
                return new DictionaryParameterBuilder(defConn.DatabaseType);
            });

            services.AddSingleton<ResultMapper>();

            services.AddScoped<IProcedureExecutor, ProcedureExecutor>();
            services.AddScoped<ITransactionalProcedureExecutor, TransactionalProcedureExecutor>();
            services.AddScoped<ISyncProcedureExecutor, SyncProcedureExecutor>();
            services.AddScoped<ISyncTransactionalProcedureExecutor, SyncTransactionalProcedureExecutor>();

            return services;
        }

        private static void RegisterDataAccessServicesFromSingleton(IServiceCollection services)
        {
            services.AddSingleton(sp => sp.GetRequiredService<ProcedureOptions>().NamingConvention);

            services.AddSingleton(sp =>
            {
                var options = sp.GetRequiredService<ProcedureOptions>();
                ConnectionConfig defConn;
                if (!options.Connections.TryGetValue("Default", out defConn!))
                    defConn = GetFirstConnection(options);
                return new DbConnectionFactory(defConn);
            });

            services.AddSingleton<ProcedureRegistry>();

            services.AddSingleton(sp =>
            {
                var registry = sp.GetRequiredService<ProcedureRegistry>();
                var options = sp.GetRequiredService<ProcedureOptions>();
                ConnectionConfig defConn;
                if (!options.Connections.TryGetValue("Default", out defConn!))
                    defConn = GetFirstConnection(options);
                return new DynamicProcedureBuilder(registry, defConn.DatabaseType);
            });

            services.AddSingleton(sp =>
            {
                var options = sp.GetRequiredService<ProcedureOptions>();
                ConnectionConfig defConn;
                if (!options.Connections.TryGetValue("Default", out defConn!))
                    defConn = GetFirstConnection(options);
                return new DictionaryParameterBuilder(defConn.DatabaseType);
            });

            services.AddSingleton<ResultMapper>();

            services.AddScoped<IProcedureExecutor, ProcedureExecutor>();
            services.AddScoped<ITransactionalProcedureExecutor, TransactionalProcedureExecutor>();
            services.AddScoped<ISyncProcedureExecutor, SyncProcedureExecutor>();
            services.AddScoped<ISyncTransactionalProcedureExecutor, SyncTransactionalProcedureExecutor>();
        }

        private static ConnectionConfig GetFirstConnection(ProcedureOptions options)
        {
            foreach (var connection in options.Connections)
                return connection.Value;
            throw new InvalidOperationException("No connections configured");
        }
    }
}
