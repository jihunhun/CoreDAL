using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Linq;
using Dapper;
using Microsoft.Extensions.Logging;
using CoreDAL.DataAccess.Configuration;
using CoreDAL.DataAccess.Converters;
using CoreDAL.DataAccess.Base;
using CoreDAL.DataAccess.Exceptions;
using CoreDAL.DataAccess.Executors;
using CoreDAL.DataAccess.Registry;

namespace CoreDAL.DataAccess.Executors.Internal
{
    /// <summary>
    /// 동기 프로시저 실행자 구현
    /// </summary>
    public class SyncProcedureExecutor : ISyncProcedureExecutor
    {
        protected readonly DbConnectionFactory _connectionFactory;
        protected readonly ProcedureRegistry _registry;
        protected readonly DynamicProcedureBuilder _parameterBuilder;
        protected readonly ProcedureOptions _options;
        protected readonly ResultMapper _resultMapper;
        protected readonly DictionaryParameterBuilder _dictParamBuilder;
        protected readonly ILogger<SyncProcedureExecutor>? _logger;

        public SyncProcedureExecutor(
            DbConnectionFactory connectionFactory,
            ProcedureRegistry registry,
            DynamicProcedureBuilder parameterBuilder,
            ProcedureOptions options,
            ResultMapper resultMapper,
            DictionaryParameterBuilder dictParamBuilder,
            ILogger<SyncProcedureExecutor>? logger = null)
        {
            _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _parameterBuilder = parameterBuilder ?? throw new ArgumentNullException(nameof(parameterBuilder));
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _resultMapper = resultMapper ?? throw new ArgumentNullException(nameof(resultMapper));
            _dictParamBuilder = dictParamBuilder ?? throw new ArgumentNullException(nameof(dictParamBuilder));
            _logger = logger;
        }

        public IEnumerable<TResult> Execute<TResult, TParameter>(TParameter parameter)
            where TResult : class
            where TParameter : ProcedureParameter
        {
            var response = ExecuteWithOutput<TResult, TParameter>(parameter);
            return response.Data ?? Enumerable.Empty<TResult>();
        }

        public IEnumerable<TResult> Execute<TResult, TParameter>(
            string procedureName,
            TParameter parameter)
            where TResult : class
            where TParameter : ProcedureParameter
        {
            var response = ExecuteWithOutput<TResult, TParameter>(procedureName, parameter);
            return response.Data ?? Enumerable.Empty<TResult>();
        }

        public ProcedureResponse<TResult> ExecuteWithOutput<TResult, TParameter>(TParameter parameter)
            where TResult : class
            where TParameter : ProcedureParameter
        {
            var stopwatch = Stopwatch.StartNew();
            var response = new ProcedureResponse<TResult>();

            try
            {
                var metadata = _registry.GetMetadata(parameter.GetType());
                var dynamicParams = _parameterBuilder.BuildParameters(parameter);

                LogProcedureExecution(metadata.FullProcedureName, "ExecuteWithOutput");

                using var connection = _connectionFactory.CreateConnection();

                var commandTimeout = metadata.CommandTimeout ?? _options.DefaultCommandTimeout;

                var results = connection.Query<TResult>(
                    metadata.FullProcedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: commandTimeout
                );

                _parameterBuilder.MapOutputParameters(parameter, dynamicParams);

                response.Data = results;
                response.OutputParameters = _parameterBuilder.ExtractOutputParameters(metadata, dynamicParams);
                response.ReturnValue = _parameterBuilder.ExtractReturnValue(metadata, dynamicParams);
                response.IsSuccess = true;
                response.ExecutionTimeMs = stopwatch.Elapsed.TotalMilliseconds;

                LogProcedureSuccess(metadata.FullProcedureName, stopwatch.Elapsed.TotalMilliseconds, results.Count());

                return response;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                response.IsSuccess = false;
                response.ErrorMessage = ex.Message;
                response.ExecutionTimeMs = stopwatch.Elapsed.TotalMilliseconds;

                LogProcedureError(parameter.GetType().Name, ex);

                throw new ProcedureExecutionException(
                    TryGetFullNameSafe(parameter),
                    $"Failed to execute procedure: {ex.Message}",
                    ex);
            }
        }

        public ProcedureResponse<TResult> ExecuteWithOutput<TResult, TParameter>(
            string procedureName,
            TParameter parameter)
            where TResult : class
            where TParameter : ProcedureParameter
        {
            var stopwatch = Stopwatch.StartNew();
            var response = new ProcedureResponse<TResult>();

            try
            {
                var metadata = _registry.GetMetadata(parameter.GetType());
                var dynamicParams = _parameterBuilder.BuildParameters(parameter);

                LogProcedureExecution(procedureName, "ExecuteWithOutput");

                using var connection = _connectionFactory.CreateConnection();

                var commandTimeout = metadata.CommandTimeout ?? _options.DefaultCommandTimeout;

                var results = connection.Query<TResult>(
                    procedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: commandTimeout
                );

                _parameterBuilder.MapOutputParameters(parameter, dynamicParams);

                response.Data = results;
                response.OutputParameters = _parameterBuilder.ExtractOutputParameters(metadata, dynamicParams);
                response.ReturnValue = _parameterBuilder.ExtractReturnValue(metadata, dynamicParams);
                response.IsSuccess = true;
                response.ExecutionTimeMs = stopwatch.Elapsed.TotalMilliseconds;

                LogProcedureSuccess(procedureName, stopwatch.Elapsed.TotalMilliseconds, results.Count());

                return response;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                response.IsSuccess = false;
                response.ErrorMessage = ex.Message;
                response.ExecutionTimeMs = stopwatch.Elapsed.TotalMilliseconds;

                LogProcedureError(procedureName, ex);

                throw new ProcedureExecutionException(
                    procedureName,
                    $"Failed to execute procedure: {ex.Message}",
                    ex);
            }
        }

        public PagedProcedureResult<TResult> ExecutePaged<TResult, TParameter>(TParameter parameter)
            where TResult : class
            where TParameter : PagedProcedureParameter
        {
            var response = ExecuteWithOutput<TResult, TParameter>(parameter);

            return new PagedProcedureResult<TResult>
            {
                Items = response.Data ?? Enumerable.Empty<TResult>(),
                TotalCount = parameter.TotalCount ?? 0,
                PageNumber = parameter.PageNumber,
                PageSize = parameter.PageSize
            };
        }

        public PagedProcedureResult<TResult> ExecutePaged<TResult, TParameter>(
            string procedureName,
            TParameter parameter)
            where TResult : class
            where TParameter : PagedProcedureParameter
        {
            var response = ExecuteWithOutput<TResult, TParameter>(procedureName, parameter);

            return new PagedProcedureResult<TResult>
            {
                Items = response.Data ?? Enumerable.Empty<TResult>(),
                TotalCount = parameter.TotalCount ?? 0,
                PageNumber = parameter.PageNumber,
                PageSize = parameter.PageSize
            };
        }

        public ProcedureScalarResult<T> ExecuteScalar<T, TParameter>(TParameter parameter)
            where TParameter : ProcedureParameter
        {
            var stopwatch = Stopwatch.StartNew();
            var result = new ProcedureScalarResult<T>();

            try
            {
                var metadata = _registry.GetMetadata(parameter.GetType());
                var dynamicParams = _parameterBuilder.BuildParameters(parameter);

                LogProcedureExecution(metadata.FullProcedureName, "ExecuteScalar");

                using var connection = _connectionFactory.CreateConnection();

                var commandTimeout = metadata.CommandTimeout ?? _options.DefaultCommandTimeout;

                var value = connection.ExecuteScalar<T>(
                    metadata.FullProcedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: commandTimeout
                );

                _parameterBuilder.MapOutputParameters(parameter, dynamicParams);

                result.Value = value;
                result.OutputParameters = _parameterBuilder.ExtractOutputParameters(metadata, dynamicParams);
                result.ReturnValue = _parameterBuilder.ExtractReturnValue(metadata, dynamicParams);
                result.IsSuccess = true;

                LogProcedureSuccess(metadata.FullProcedureName, stopwatch.Elapsed.TotalMilliseconds, 1);

                return result;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                result.IsSuccess = false;
                result.ErrorMessage = ex.Message;

                LogProcedureError(parameter.GetType().Name, ex);

                throw new ProcedureExecutionException(
                    TryGetFullNameSafe(parameter),
                    $"Failed to execute scalar procedure: {ex.Message}",
                    ex);
            }
        }

        public ProcedureScalarResult<T> ExecuteScalar<T, TParameter>(
            string procedureName,
            TParameter parameter)
            where TParameter : ProcedureParameter
        {
            var stopwatch = Stopwatch.StartNew();
            var result = new ProcedureScalarResult<T>();

            try
            {
                var metadata = _registry.GetMetadata(parameter.GetType());
                var dynamicParams = _parameterBuilder.BuildParameters(parameter);

                LogProcedureExecution(procedureName, "ExecuteScalar");

                using var connection = _connectionFactory.CreateConnection();

                var commandTimeout = metadata.CommandTimeout ?? _options.DefaultCommandTimeout;

                var value = connection.ExecuteScalar<T>(
                    procedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: commandTimeout
                );

                _parameterBuilder.MapOutputParameters(parameter, dynamicParams);

                result.Value = value;
                result.OutputParameters = _parameterBuilder.ExtractOutputParameters(metadata, dynamicParams);
                result.ReturnValue = _parameterBuilder.ExtractReturnValue(metadata, dynamicParams);
                result.IsSuccess = true;

                LogProcedureSuccess(procedureName, stopwatch.Elapsed.TotalMilliseconds, 1);

                return result;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                result.IsSuccess = false;
                result.ErrorMessage = ex.Message;

                LogProcedureError(procedureName, ex);

                throw new ProcedureExecutionException(
                    procedureName,
                    $"Failed to execute scalar procedure: {ex.Message}",
                    ex);
            }
        }

        public int ExecuteNonQuery<TParameter>(TParameter parameter)
            where TParameter : ProcedureParameter
        {
            var stopwatch = Stopwatch.StartNew();

            try
            {
                var metadata = _registry.GetMetadata(parameter.GetType());
                var dynamicParams = _parameterBuilder.BuildParameters(parameter);

                LogProcedureExecution(metadata.FullProcedureName, "ExecuteNonQuery");

                using var connection = _connectionFactory.CreateConnection();

                var commandTimeout = metadata.CommandTimeout ?? _options.DefaultCommandTimeout;

                var affectedRows = connection.Execute(
                    metadata.FullProcedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: commandTimeout
                );

                _parameterBuilder.MapOutputParameters(parameter, dynamicParams);

                LogProcedureSuccess(metadata.FullProcedureName, stopwatch.Elapsed.TotalMilliseconds, affectedRows);

                return affectedRows;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogProcedureError(parameter.GetType().Name, ex);

                throw new ProcedureExecutionException(
                    TryGetFullNameSafe(parameter),
                    $"Failed to execute non-query procedure: {ex.Message}",
                    ex);
            }
        }

        public int ExecuteNonQuery<TParameter>(
            string procedureName,
            TParameter parameter)
            where TParameter : ProcedureParameter
        {
            var stopwatch = Stopwatch.StartNew();

            try
            {
                var metadata = _registry.GetMetadata(parameter.GetType());
                var dynamicParams = _parameterBuilder.BuildParameters(parameter);

                LogProcedureExecution(procedureName, "ExecuteNonQuery");

                using var connection = _connectionFactory.CreateConnection();

                var commandTimeout = metadata.CommandTimeout ?? _options.DefaultCommandTimeout;

                var affectedRows = connection.Execute(
                    procedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: commandTimeout
                );

                _parameterBuilder.MapOutputParameters(parameter, dynamicParams);

                LogProcedureSuccess(procedureName, stopwatch.Elapsed.TotalMilliseconds, affectedRows);

                return affectedRows;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogProcedureError(procedureName, ex);

                throw new ProcedureExecutionException(
                    procedureName,
                    $"Failed to execute non-query procedure: {ex.Message}",
                    ex);
            }
        }

        public (IEnumerable<T1>, IEnumerable<T2>) ExecuteMultiple<T1, T2, TParameter>(TParameter parameter)
            where T1 : class
            where T2 : class
            where TParameter : ProcedureParameter
        {
            var stopwatch = Stopwatch.StartNew();

            try
            {
                var metadata = _registry.GetMetadata(parameter.GetType());
                var dynamicParams = _parameterBuilder.BuildParameters(parameter);

                LogProcedureExecution(metadata.FullProcedureName, "ExecuteMultiple");

                using var connection = _connectionFactory.CreateConnection();

                var commandTimeout = metadata.CommandTimeout ?? _options.DefaultCommandTimeout;

                using var multi = connection.QueryMultiple(
                    metadata.FullProcedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: commandTimeout
                );

                var result1 = multi.Read<T1>();
                var result2 = multi.Read<T2>();

                _parameterBuilder.MapOutputParameters(parameter, dynamicParams);

                LogProcedureSuccess(
                    metadata.FullProcedureName,
                    stopwatch.Elapsed.TotalMilliseconds,
                    result1.Count() + result2.Count());

                return (result1, result2);
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogProcedureError(parameter.GetType().Name, ex);

                throw new ProcedureExecutionException(
                    TryGetFullNameSafe(parameter),
                    $"Failed to execute multiple result procedure: {ex.Message}",
                    ex);
            }
        }

        public (IEnumerable<T1>, IEnumerable<T2>) ExecuteMultiple<T1, T2, TParameter>(
            string procedureName,
            TParameter parameter)
            where T1 : class
            where T2 : class
            where TParameter : ProcedureParameter
        {
            var stopwatch = Stopwatch.StartNew();

            try
            {
                var metadata = _registry.GetMetadata(parameter.GetType());
                var dynamicParams = _parameterBuilder.BuildParameters(parameter);

                LogProcedureExecution(procedureName, "ExecuteMultiple");

                using var connection = _connectionFactory.CreateConnection();

                var commandTimeout = metadata.CommandTimeout ?? _options.DefaultCommandTimeout;

                using var multi = connection.QueryMultiple(
                    procedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: commandTimeout
                );

                var result1 = multi.Read<T1>();
                var result2 = multi.Read<T2>();

                _parameterBuilder.MapOutputParameters(parameter, dynamicParams);

                LogProcedureSuccess(
                    procedureName,
                    stopwatch.Elapsed.TotalMilliseconds,
                    result1.Count() + result2.Count());

                return (result1, result2);
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogProcedureError(procedureName, ex);

                throw new ProcedureExecutionException(
                    procedureName,
                    $"Failed to execute multiple result procedure: {ex.Message}",
                    ex);
            }
        }

        public (IEnumerable<T1>, IEnumerable<T2>, IEnumerable<T3>) ExecuteMultiple<T1, T2, T3, TParameter>(TParameter parameter)
            where T1 : class
            where T2 : class
            where T3 : class
            where TParameter : ProcedureParameter
        {
            var stopwatch = Stopwatch.StartNew();

            try
            {
                var metadata = _registry.GetMetadata(parameter.GetType());
                var dynamicParams = _parameterBuilder.BuildParameters(parameter);

                LogProcedureExecution(metadata.FullProcedureName, "ExecuteMultiple");

                using var connection = _connectionFactory.CreateConnection();

                var commandTimeout = metadata.CommandTimeout ?? _options.DefaultCommandTimeout;

                using var multi = connection.QueryMultiple(
                    metadata.FullProcedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: commandTimeout
                );

                var result1 = multi.Read<T1>();
                var result2 = multi.Read<T2>();
                var result3 = multi.Read<T3>();

                _parameterBuilder.MapOutputParameters(parameter, dynamicParams);

                LogProcedureSuccess(
                    metadata.FullProcedureName,
                    stopwatch.Elapsed.TotalMilliseconds,
                    result1.Count() + result2.Count() + result3.Count());

                return (result1, result2, result3);
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogProcedureError(parameter.GetType().Name, ex);

                throw new ProcedureExecutionException(
                    TryGetFullNameSafe(parameter),
                    $"Failed to execute multiple result procedure: {ex.Message}",
                    ex);
            }
        }

        public (IEnumerable<T1>, IEnumerable<T2>, IEnumerable<T3>) ExecuteMultiple<T1, T2, T3, TParameter>(
            string procedureName,
            TParameter parameter)
            where T1 : class
            where T2 : class
            where T3 : class
            where TParameter : ProcedureParameter
        {
            var stopwatch = Stopwatch.StartNew();

            try
            {
                var metadata = _registry.GetMetadata(parameter.GetType());
                var dynamicParams = _parameterBuilder.BuildParameters(parameter);

                LogProcedureExecution(procedureName, "ExecuteMultiple");

                using var connection = _connectionFactory.CreateConnection();

                var commandTimeout = metadata.CommandTimeout ?? _options.DefaultCommandTimeout;

                using var multi = connection.QueryMultiple(
                    procedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: commandTimeout
                );

                var result1 = multi.Read<T1>();
                var result2 = multi.Read<T2>();
                var result3 = multi.Read<T3>();

                _parameterBuilder.MapOutputParameters(parameter, dynamicParams);

                LogProcedureSuccess(
                    procedureName,
                    stopwatch.Elapsed.TotalMilliseconds,
                    result1.Count() + result2.Count() + result3.Count());

                return (result1, result2, result3);
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogProcedureError(procedureName, ex);

                throw new ProcedureExecutionException(
                    procedureName,
                    $"Failed to execute multiple result procedure: {ex.Message}",
                    ex);
            }
        }

        public void Execute<TParameter>(TParameter parameter)
            where TParameter : ProcedureParameter
        {
            var stopwatch = Stopwatch.StartNew();

            try
            {
                var metadata = _registry.GetMetadata(parameter.GetType());
                var dynamicParams = _parameterBuilder.BuildParameters(parameter);

                LogProcedureExecution(metadata.FullProcedureName, "ExecuteWithSelfMapping");

                using var connection = _connectionFactory.CreateConnection();
                var commandTimeout = metadata.CommandTimeout ?? _options.DefaultCommandTimeout;

                var results = connection.Query<dynamic>(
                    metadata.FullProcedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: commandTimeout
                );

                _parameterBuilder.MapOutputParameters(parameter, dynamicParams);

                var firstResult = results?.FirstOrDefault();
                if (firstResult != null)
                {
                    _resultMapper.MapResultToParameter(parameter, firstResult);
                }

                LogProcedureSuccess(metadata.FullProcedureName, stopwatch.Elapsed.TotalMilliseconds,
                    results?.Count() ?? 0);
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogProcedureError(parameter.GetType().Name, ex);
                throw new ProcedureExecutionException(
                    TryGetFullNameSafe(parameter),
                    $"Failed to execute procedure with self-mapping: {ex.Message}",
                    ex);
            }
        }

        public void Execute<TParameter>(
            string procedureName,
            TParameter parameter)
            where TParameter : ProcedureParameter
        {
            var stopwatch = Stopwatch.StartNew();

            try
            {
                var metadata = _registry.GetMetadata(parameter.GetType());
                var dynamicParams = _parameterBuilder.BuildParameters(parameter);

                LogProcedureExecution(procedureName, "ExecuteWithSelfMapping");

                using var connection = _connectionFactory.CreateConnection();
                var commandTimeout = metadata.CommandTimeout ?? _options.DefaultCommandTimeout;

                var results = connection.Query<dynamic>(
                    procedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: commandTimeout
                );

                _parameterBuilder.MapOutputParameters(parameter, dynamicParams);

                var firstResult = results?.FirstOrDefault();
                if (firstResult != null)
                {
                    _resultMapper.MapResultToParameter(parameter, firstResult);
                }

                LogProcedureSuccess(procedureName, stopwatch.Elapsed.TotalMilliseconds,
                    results?.Count() ?? 0);
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogProcedureError(procedureName, ex);
                throw new ProcedureExecutionException(
                    procedureName,
                    $"Failed to execute procedure with self-mapping: {ex.Message}",
                    ex);
            }
        }

        public IEnumerable<TResult> ExecuteWithAdditionalResult<TParameter, TResult>(TParameter parameter)
            where TParameter : ProcedureParameter
            where TResult : class
        {
            var stopwatch = Stopwatch.StartNew();

            try
            {
                var metadata = _registry.GetMetadata(parameter.GetType());
                var dynamicParams = _parameterBuilder.BuildParameters(parameter);

                LogProcedureExecution(metadata.FullProcedureName, "ExecuteWithAdditionalResult");

                using var connection = _connectionFactory.CreateConnection();
                var commandTimeout = metadata.CommandTimeout ?? _options.DefaultCommandTimeout;

                using var multi = connection.QueryMultiple(
                    metadata.FullProcedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: commandTimeout
                );

                var firstResults = multi.Read<dynamic>();
                var firstResult = firstResults?.FirstOrDefault();
                if (firstResult != null)
                {
                    _resultMapper.MapResultToParameter(parameter, firstResult);
                }

                var secondResults = multi.Read<TResult>();

                _parameterBuilder.MapOutputParameters(parameter, dynamicParams);

                LogProcedureSuccess(
                    metadata.FullProcedureName,
                    stopwatch.Elapsed.TotalMilliseconds,
                    (firstResults?.Count() ?? 0) + secondResults.Count());

                return secondResults;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogProcedureError(parameter.GetType().Name, ex);
                throw new ProcedureExecutionException(
                    TryGetFullNameSafe(parameter),
                    $"Failed to execute procedure with additional result: {ex.Message}",
                    ex);
            }
        }

        public IEnumerable<TResult> ExecuteWithAdditionalResult<TParameter, TResult>(
            string procedureName,
            TParameter parameter)
            where TParameter : ProcedureParameter
            where TResult : class
        {
            var stopwatch = Stopwatch.StartNew();

            try
            {
                var metadata = _registry.GetMetadata(parameter.GetType());
                var dynamicParams = _parameterBuilder.BuildParameters(parameter);

                LogProcedureExecution(procedureName, "ExecuteWithAdditionalResult");

                using var connection = _connectionFactory.CreateConnection();
                var commandTimeout = metadata.CommandTimeout ?? _options.DefaultCommandTimeout;

                using var multi = connection.QueryMultiple(
                    procedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: commandTimeout
                );

                var firstResults = multi.Read<dynamic>();
                var firstResult = firstResults?.FirstOrDefault();
                if (firstResult != null)
                {
                    _resultMapper.MapResultToParameter(parameter, firstResult);
                }

                var secondResults = multi.Read<TResult>();

                _parameterBuilder.MapOutputParameters(parameter, dynamicParams);

                LogProcedureSuccess(
                    procedureName,
                    stopwatch.Elapsed.TotalMilliseconds,
                    (firstResults?.Count() ?? 0) + secondResults.Count());

                return secondResults;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogProcedureError(procedureName, ex);
                throw new ProcedureExecutionException(
                    procedureName,
                    $"Failed to execute procedure with additional result: {ex.Message}",
                    ex);
            }
        }

        // --------------------------------------------------------------------
        // Dictionary 파라미터 동적 메서드 구현
        // --------------------------------------------------------------------

        /// <summary>
        /// 프로시저 실행 및 DataTable 반환 (Dictionary 파라미터)
        /// </summary>
        public DataTable Execute(
            string procedureName,
            Dictionary<string, object?>? parameters = null)
        {
            var stopwatch = Stopwatch.StartNew();

            try
            {
                var dynamicParams = _dictParamBuilder.Build(parameters);

                LogProcedureExecution(procedureName, "ExecuteDynamic");

                using var connection = _connectionFactory.CreateConnection();
                using var reader = connection.ExecuteReader(
                    procedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: _options.DefaultCommandTimeout
                );

                var dataTable = DataTableResultMapper.ToDataTable(reader);

                LogProcedureSuccess(procedureName, stopwatch.Elapsed.TotalMilliseconds, dataTable.Rows.Count);

                return dataTable;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogProcedureError(procedureName, ex);
                throw new ProcedureExecutionException(
                    procedureName,
                    $"Failed to execute dynamic procedure: {ex.Message}",
                    ex);
            }
        }

        /// <summary>
        /// 프로시저 실행 및 TResult 컬렉션 반환 (Dictionary 파라미터)
        /// </summary>
        public IEnumerable<TResult> Execute<TResult>(
            string procedureName,
            Dictionary<string, object?>? parameters = null)
            where TResult : class
        {
            var stopwatch = Stopwatch.StartNew();

            try
            {
                var dynamicParams = _dictParamBuilder.Build(parameters);

                LogProcedureExecution(procedureName, "ExecuteDynamicTyped");

                using var connection = _connectionFactory.CreateConnection();
                var results = connection.Query<TResult>(
                    procedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: _options.DefaultCommandTimeout
                );

                LogProcedureSuccess(procedureName, stopwatch.Elapsed.TotalMilliseconds, results.Count());

                return results;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogProcedureError(procedureName, ex);
                throw new ProcedureExecutionException(
                    procedureName,
                    $"Failed to execute dynamic typed procedure: {ex.Message}",
                    ex);
            }
        }

        /// <summary>
        /// 결과 없는 프로시저 실행 (Dictionary 파라미터)
        /// </summary>
        public int ExecuteNonQuery(
            string procedureName,
            Dictionary<string, object?>? parameters = null)
        {
            var stopwatch = Stopwatch.StartNew();

            try
            {
                var dynamicParams = _dictParamBuilder.Build(parameters);

                LogProcedureExecution(procedureName, "ExecuteNonQueryDynamic");

                using var connection = _connectionFactory.CreateConnection();
                var affectedRows = connection.Execute(
                    procedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: _options.DefaultCommandTimeout
                );

                LogProcedureSuccess(procedureName, stopwatch.Elapsed.TotalMilliseconds, affectedRows);

                return affectedRows;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogProcedureError(procedureName, ex);
                throw new ProcedureExecutionException(
                    procedureName,
                    $"Failed to execute dynamic non-query procedure: {ex.Message}",
                    ex);
            }
        }

        /// <summary>
        /// 스칼라 값 반환 프로시저 실행 (Dictionary 파라미터)
        /// </summary>
        public T? ExecuteScalar<T>(
            string procedureName,
            Dictionary<string, object?>? parameters = null)
        {
            var stopwatch = Stopwatch.StartNew();

            try
            {
                var dynamicParams = _dictParamBuilder.Build(parameters);

                LogProcedureExecution(procedureName, "ExecuteScalarDynamic");

                using var connection = _connectionFactory.CreateConnection();
                var value = connection.ExecuteScalar<T>(
                    procedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: _options.DefaultCommandTimeout
                );

                LogProcedureSuccess(procedureName, stopwatch.Elapsed.TotalMilliseconds, 1);

                return value;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogProcedureError(procedureName, ex);
                throw new ProcedureExecutionException(
                    procedureName,
                    $"Failed to execute dynamic scalar procedure: {ex.Message}",
                    ex);
            }
        }

        /// <summary>
        /// OUTPUT 파라미터 포함 프로시저 실행 (Dictionary 파라미터)
        /// </summary>
        public DynamicProcedureResult ExecuteWithOutput(
            string procedureName,
            Dictionary<string, object?> parameters,
            IEnumerable<string>? outputParameterNames = null,
            bool includeReturnValue = false)
        {
            var stopwatch = Stopwatch.StartNew();
            var result = new DynamicProcedureResult();

            try
            {
                var dynamicParams = _dictParamBuilder.Build(parameters, outputParameterNames, includeReturnValue);

                LogProcedureExecution(procedureName, "ExecuteWithOutputDynamic");

                using var connection = _connectionFactory.CreateConnection();
                using var reader = connection.ExecuteReader(
                    procedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: _options.DefaultCommandTimeout
                );

                result.Data = DataTableResultMapper.ToDataTable(reader);
                result.OutputParameters = _dictParamBuilder.ExtractOutputParameters(
                    dynamicParams, outputParameterNames);
                
                if (includeReturnValue)
                {
                    result.ReturnValue = _dictParamBuilder.ExtractReturnValue(dynamicParams);
                }
                
                result.IsSuccess = true;
                result.ExecutionTimeMs = stopwatch.Elapsed.TotalMilliseconds;

                LogProcedureSuccess(procedureName, stopwatch.Elapsed.TotalMilliseconds, result.Data.Rows.Count);

                return result;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                result.IsSuccess = false;
                result.ErrorMessage = ex.Message;
                result.ExecutionTimeMs = stopwatch.Elapsed.TotalMilliseconds;

                LogProcedureError(procedureName, ex);
                throw new ProcedureExecutionException(
                    procedureName,
                    $"Failed to execute dynamic procedure with output: {ex.Message}",
                    ex);
            }
        }

        // --------------------------------------------------------------------
        // Logging helpers
        // --------------------------------------------------------------------
        private void LogProcedureExecution(string procedureName, string operationType)
        {
            if (_options.EnableQueryLogging && _logger != null)
            {
                _logger.LogInformation(
                    "Executing procedure '{ProcedureName}' ({OperationType})",
                    procedureName, operationType);
            }
        }

        private void LogProcedureSuccess(string procedureName, double executionTimeMs, int rowCount)
        {
            if (_options.EnablePerformanceLogging && _logger != null)
            {
                _logger.LogInformation(
                    "Procedure '{ProcedureName}' completed successfully in {ExecutionTime}ms. Rows affected: {RowCount}",
                    procedureName, executionTimeMs, rowCount);
            }
        }

        private void LogProcedureError(string procedureNameOrType, Exception exception)
        {
            if (_logger != null)
            {
                _logger.LogError(exception,
                    "Error executing procedure '{ProcedureNameOrType}': {ErrorMessage}",
                    procedureNameOrType, exception.Message);
            }
        }

        private string TryGetFullNameSafe(ProcedureParameter parameter)
        {
            try
            {
                return _registry.GetMetadata(parameter.GetType()).FullProcedureName;
            }
            catch
            {
                return parameter.GetType().Name;
            }
        }
    }
}
