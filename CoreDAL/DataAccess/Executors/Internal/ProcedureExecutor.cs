using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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
    /// 프로시저 실행자 구현 (A안 적용: 모든 비제네릭 오버로드 제거)
    /// </summary>
    public class ProcedureExecutor : IProcedureExecutor
    {
        protected readonly DbConnectionFactory _connectionFactory;
        protected readonly ProcedureRegistry _registry;
        protected readonly DynamicProcedureBuilder _parameterBuilder;
        protected readonly ProcedureOptions _options;
        protected readonly ResultMapper _resultMapper;
        protected readonly DictionaryParameterBuilder _dictParamBuilder;
        protected readonly ILogger<ProcedureExecutor>? _logger;

        /// <summary>
        /// ProcedureExecutor 생성자
        /// </summary>
        /// <param name="connectionFactory">데이터베이스 연결 팩토리</param>
        /// <param name="registry">프로시저 메타데이터 레지스트리</param>
        /// <param name="parameterBuilder">파라미터 빌더</param>
        /// <param name="options">프로시저 옵션</param>
        /// <param name="resultMapper">결과 매퍼 (TParameter 단일 제네릭 지원)</param>
        /// <param name="dictParamBuilder">Dictionary 파라미터 빌더 (동적 메서드 지원)</param>
        /// <param name="logger">로거 (선택사항)</param>
        public ProcedureExecutor(
            DbConnectionFactory connectionFactory,
            ProcedureRegistry registry,
            DynamicProcedureBuilder parameterBuilder,
            ProcedureOptions options,
            ResultMapper resultMapper,
            DictionaryParameterBuilder dictParamBuilder,
            ILogger<ProcedureExecutor>? logger = null)
        {
            _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _parameterBuilder = parameterBuilder ?? throw new ArgumentNullException(nameof(parameterBuilder));
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _resultMapper = resultMapper ?? throw new ArgumentNullException(nameof(resultMapper));
            _dictParamBuilder = dictParamBuilder ?? throw new ArgumentNullException(nameof(dictParamBuilder));
            _logger = logger;
        }

        // --------------------------------------------------------------------
        // Query (result set)
        // --------------------------------------------------------------------
        public async Task<IEnumerable<TResult>> ExecuteAsync<TResult, TParameter>(
            TParameter parameter,
            CancellationToken cancellationToken = default)
            where TResult : class
            where TParameter : ProcedureParameter
        {
            var response = await ExecuteWithOutputAsync<TResult, TParameter>(parameter, cancellationToken);
            return response.Data ?? Enumerable.Empty<TResult>();
        }

        public async Task<IEnumerable<TResult>> ExecuteAsync<TResult, TParameter>(
            string procedureName,
            TParameter parameter,
            CancellationToken cancellationToken = default)
            where TResult : class
            where TParameter : ProcedureParameter
        {
            var response = await ExecuteWithOutputAsync<TResult, TParameter>(procedureName, parameter, cancellationToken);
            return response.Data ?? Enumerable.Empty<TResult>();
        }

        public async Task<ProcedureResponse<TResult>> ExecuteWithOutputAsync<TResult, TParameter>(
            TParameter parameter,
            CancellationToken cancellationToken = default)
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

                var results = await connection.QueryAsync<TResult>(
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

        public async Task<ProcedureResponse<TResult>> ExecuteWithOutputAsync<TResult, TParameter>(
            string procedureName,
            TParameter parameter,
            CancellationToken cancellationToken = default)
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

                var results = await connection.QueryAsync<TResult>(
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

        // --------------------------------------------------------------------
        // Paged
        // --------------------------------------------------------------------
        public async Task<PagedProcedureResult<TResult>> ExecutePagedAsync<TResult, TParameter>(
            TParameter parameter,
            CancellationToken cancellationToken = default)
            where TResult : class
            where TParameter : PagedProcedureParameter
        {
            var response = await ExecuteWithOutputAsync<TResult, TParameter>(parameter, cancellationToken);

            return new PagedProcedureResult<TResult>
            {
                Items = response.Data ?? Enumerable.Empty<TResult>(),
                TotalCount = parameter.TotalCount ?? 0,
                PageNumber = parameter.PageNumber,
                PageSize = parameter.PageSize
            };
        }

        public async Task<PagedProcedureResult<TResult>> ExecutePagedAsync<TResult, TParameter>(
            string procedureName,
            TParameter parameter,
            CancellationToken cancellationToken = default)
            where TResult : class
            where TParameter : PagedProcedureParameter
        {
            var response = await ExecuteWithOutputAsync<TResult, TParameter>(procedureName, parameter, cancellationToken);

            return new PagedProcedureResult<TResult>
            {
                Items = response.Data ?? Enumerable.Empty<TResult>(),
                TotalCount = parameter.TotalCount ?? 0,
                PageNumber = parameter.PageNumber,
                PageSize = parameter.PageSize
            };
        }

        // --------------------------------------------------------------------
        // Scalar
        // --------------------------------------------------------------------
        public async Task<ProcedureScalarResult<T>> ExecuteScalarAsync<T, TParameter>(
            TParameter parameter,
            CancellationToken cancellationToken = default)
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

                var value = await connection.ExecuteScalarAsync<T>(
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

        public async Task<ProcedureScalarResult<T>> ExecuteScalarAsync<T, TParameter>(
            string procedureName,
            TParameter parameter,
            CancellationToken cancellationToken = default)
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

                var value = await connection.ExecuteScalarAsync<T>(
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

        // --------------------------------------------------------------------
        // NonQuery
        // --------------------------------------------------------------------
        public async Task<int> ExecuteNonQueryAsync<TParameter>(
            TParameter parameter,
            CancellationToken cancellationToken = default)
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

                var affectedRows = await connection.ExecuteAsync(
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

        public async Task<int> ExecuteNonQueryAsync<TParameter>(
            string procedureName,
            TParameter parameter,
            CancellationToken cancellationToken = default)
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

                var affectedRows = await connection.ExecuteAsync(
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

        // --------------------------------------------------------------------
        // Multiple result sets
        // --------------------------------------------------------------------
        public async Task<(IEnumerable<T1>, IEnumerable<T2>)> ExecuteMultipleAsync<T1, T2, TParameter>(
            TParameter parameter,
            CancellationToken cancellationToken = default)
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

                using var multi = await connection.QueryMultipleAsync(
                    metadata.FullProcedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: commandTimeout
                );

                var result1 = await multi.ReadAsync<T1>();
                var result2 = await multi.ReadAsync<T2>();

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

        public async Task<(IEnumerable<T1>, IEnumerable<T2>)> ExecuteMultipleAsync<T1, T2, TParameter>(
            string procedureName,
            TParameter parameter,
            CancellationToken cancellationToken = default)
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

                using var multi = await connection.QueryMultipleAsync(
                    procedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: commandTimeout
                );

                var result1 = await multi.ReadAsync<T1>();
                var result2 = await multi.ReadAsync<T2>();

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

        public async Task<(IEnumerable<T1>, IEnumerable<T2>, IEnumerable<T3>)> ExecuteMultipleAsync<T1, T2, T3, TParameter>(
            TParameter parameter,
            CancellationToken cancellationToken = default)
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

                using var multi = await connection.QueryMultipleAsync(
                    metadata.FullProcedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: commandTimeout
                );

                var result1 = await multi.ReadAsync<T1>();
                var result2 = await multi.ReadAsync<T2>();
                var result3 = await multi.ReadAsync<T3>();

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

        public async Task<(IEnumerable<T1>, IEnumerable<T2>, IEnumerable<T3>)> ExecuteMultipleAsync<T1, T2, T3, TParameter>(
            string procedureName,
            TParameter parameter,
            CancellationToken cancellationToken = default)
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

                using var multi = await connection.QueryMultipleAsync(
                    procedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: commandTimeout
                );

                var result1 = await multi.ReadAsync<T1>();
                var result2 = await multi.ReadAsync<T2>();
                var result3 = await multi.ReadAsync<T3>();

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

        // --------------------------------------------------------------------
        // TParameter 단일 제네릭 구현
        // Convention 기반 자동 매핑을 사용한 프로시저 실행
        // --------------------------------------------------------------------

        /// <summary>
        /// TParameter만 사용하여 프로시저를 실행하고 결과를 같은 파라미터 객체에 자동 매핑합니다.
        /// </summary>
        /// <typeparam name="TParameter">파라미터 타입 (ProcedureParameter 상속 필수)</typeparam>
        /// <param name="parameter">입력 파라미터 및 결과를 받을 객체</param>
        /// <param name="cancellationToken">취소 토큰</param>
        /// <returns>작업 완료를 나타내는 Task</returns>
        /// <remarks>
        /// 이 메서드는 Convention 기반 자동 매핑을 사용합니다:
        /// 
        /// 매핑 규칙:
        /// - [ProcedureParam] 있음: 입력 파라미터로 전송 + SELECT 결과 매핑
        /// - [ProcedureResult] 있음: SELECT 결과 매핑 전용
        /// - 어트리뷰트 없음: SELECT 결과 매핑 전용 (기본 동작)
        /// - [ProcedureOutput] 있음: OUTPUT 파라미터로 처리
        /// - [ProcedureIgnore] 있음: 입력/출력 모두 제외
        /// 
        /// 실행 흐름:
        /// 1. TParameter에서 메타데이터 추출 (프로시저명, 파라미터 정보)
        /// 2. 입력 파라미터 빌드 및 DB로 전송
        /// 3. 프로시저 실행 (SELECT 결과 + OUTPUT 파라미터)
        /// 4. OUTPUT 파라미터를 parameter 객체에 역매핑
        /// 5. SELECT 결과의 첫 번째 행을 parameter 객체에 자동 매핑
        /// 
        /// 사용 예시:
        /// <code>
        /// [Procedure("usp_GetUserById")]
        /// public class GetUserParams : ProcedureParameter
        /// {
        ///     [ProcedureParam("@UserId")]
        ///     public int UserId { get; set; }  // 입력
        ///     
        ///     public string? UserName { get; set; }  // 결과 매핑
        ///     public string? Email { get; set; }     // 결과 매핑
        /// }
        /// 
        /// var param = new GetUserParams { UserId = 123 };
        /// await executor.ExecuteAsync(param);
        /// Console.WriteLine(param.UserName);  // 자동 매핑됨
        /// </code>
        /// 
        /// 주의사항:
        /// - 결과가 없으면(빈 결과셋) 매핑이 수행되지 않습니다
        /// - OUTPUT 파라미터와 SELECT 결과를 동시에 사용할 수 있습니다
        /// - 프로시저 이름은 [Procedure] 어트리뷰트나 네이밍 규칙으로 자동 결정됩니다
        /// </remarks>
        /// <exception cref="ProcedureExecutionException">프로시저 실행 실패 시</exception>
        public async Task ExecuteAsync<TParameter>(
            TParameter parameter,
            CancellationToken cancellationToken = default)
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

                // dynamic 타입으로 쿼리하여 결과 컬럼명 보존
                var results = await connection.QueryAsync<dynamic>(
                    metadata.FullProcedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: commandTimeout
                );

                // OUTPUT 파라미터 역매핑
                _parameterBuilder.MapOutputParameters(parameter, dynamicParams);

                // SELECT 결과의 첫 번째 행을 TParameter에 자동 매핑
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

        /// <summary>
        /// 프로시저 이름을 명시적으로 지정하여 실행하고 결과를 파라미터 객체에 자동 매핑합니다.
        /// </summary>
        /// <typeparam name="TParameter">파라미터 타입 (ProcedureParameter 상속 필수)</typeparam>
        /// <param name="procedureName">실행할 프로시저의 전체 이름 (스키마 포함 가능)</param>
        /// <param name="parameter">입력 파라미터 및 결과를 받을 객체</param>
        /// <param name="cancellationToken">취소 토큰</param>
        /// <returns>작업 완료를 나타내는 Task</returns>
        /// <remarks>
        /// 이 메서드는 [Procedure] 어트리뷰트나 네이밍 규칙을 무시하고
        /// 명시적으로 지정한 프로시저를 실행합니다.
        /// 
        /// 사용 예시:
        /// <code>
        /// var param = new GetUserParams { UserId = 123 };
        /// await executor.ExecuteAsync("dbo.usp_GetUserById", param);
        /// Console.WriteLine(param.UserName);
        /// </code>
        /// 
        /// 활용 사례:
        /// - 동적으로 프로시저 이름을 결정해야 하는 경우
        /// - 같은 파라미터 클래스로 여러 프로시저를 호출하는 경우
        /// - 테스트나 디버깅 목적으로 다른 프로시저를 호출하는 경우
        /// </remarks>
        /// <exception cref="ProcedureExecutionException">프로시저 실행 실패 시</exception>
        public async Task ExecuteAsync<TParameter>(
            string procedureName,
            TParameter parameter,
            CancellationToken cancellationToken = default)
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

                // dynamic 타입으로 쿼리하여 결과 컬럼명 보존
                var results = await connection.QueryAsync<dynamic>(
                    procedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: commandTimeout
                );

                // OUTPUT 파라미터 역매핑
                _parameterBuilder.MapOutputParameters(parameter, dynamicParams);

                // SELECT 결과의 첫 번째 행을 TParameter에 자동 매핑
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

        /// <summary>
        /// 다중 결과셋을 반환하는 프로시저를 실행합니다.
        /// 첫 번째 결과셋은 TParameter에 자동 매핑하고, 두 번째 결과셋은 TResult 컬렉션으로 반환합니다.
        /// </summary>
        /// <typeparam name="TParameter">파라미터 타입 (ProcedureParameter 상속 필수)</typeparam>
        /// <typeparam name="TResult">두 번째 결과셋의 타입 (class 타입)</typeparam>
        /// <param name="parameter">입력 파라미터 및 첫 번째 결과를 받을 객체</param>
        /// <param name="cancellationToken">취소 토큰</param>
        /// <returns>두 번째 결과셋 (TResult 컬렉션)</returns>
        /// <remarks>
        /// 이 메서드는 다중 SELECT를 반환하는 프로시저에 사용됩니다.
        /// 
        /// 결과 처리 흐름:
        /// 1. 첫 번째 결과셋의 첫 행 → TParameter에 자동 매핑
        /// 2. 두 번째 결과셋 전체 → TResult 컬렉션으로 반환
        /// 3. OUTPUT 파라미터 → TParameter에 역매핑
        /// 
        /// 사용 예시:
        /// <code>
        /// [Procedure("usp_GetUserWithOrders")]
        /// public class GetUserWithOrdersParams : ProcedureParameter
        /// {
        ///     [ProcedureParam("@UserId")]
        ///     public int UserId { get; set; }
        ///     
        ///     // 첫 번째 결과셋 (사용자 정보)
        ///     public string? UserName { get; set; }
        ///     public string? Email { get; set; }
        ///     
        ///     [ProcedureOutput("@TotalOrders")]
        ///     public int? TotalOrders { get; set; }
        /// }
        /// 
        /// public class OrderDto
        /// {
        ///     public int OrderId { get; set; }
        ///     public DateTime OrderDate { get; set; }
        ///     public decimal Amount { get; set; }
        /// }
        /// 
        /// var param = new GetUserWithOrdersParams { UserId = 123 };
        /// var orders = await executor.ExecuteWithAdditionalResultAsync&lt;GetUserWithOrdersParams, OrderDto&gt;(param);
        /// 
        /// Console.WriteLine(param.UserName);  // 첫 번째 결과 (사용자 정보)
        /// Console.WriteLine(param.TotalOrders);  // OUTPUT 파라미터
        /// foreach (var order in orders)  // 두 번째 결과 (주문 목록)
        /// {
        ///     Console.WriteLine($"{order.OrderId}: {order.Amount}");
        /// }
        /// </code>
        /// 
        /// 프로시저 예시 (SQL Server):
        /// <code>
        /// CREATE PROCEDURE usp_GetUserWithOrders
        ///     @UserId INT,
        ///     @TotalOrders INT OUTPUT
        /// AS
        /// BEGIN
        ///     -- 첫 번째 결과셋: 사용자 정보
        ///     SELECT UserName, Email FROM Users WHERE UserId = @UserId;
        ///     
        ///     -- 두 번째 결과셋: 주문 목록
        ///     SELECT OrderId, OrderDate, Amount 
        ///     FROM Orders 
        ///     WHERE UserId = @UserId;
        ///     
        ///     SELECT @TotalOrders = COUNT(*) FROM Orders WHERE UserId = @UserId;
        /// END
        /// </code>
        /// </remarks>
        /// <exception cref="ProcedureExecutionException">프로시저 실행 실패 시</exception>
        public async Task<IEnumerable<TResult>> ExecuteWithAdditionalResultAsync<TParameter, TResult>(
            TParameter parameter,
            CancellationToken cancellationToken = default)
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

                using var multi = await connection.QueryMultipleAsync(
                    metadata.FullProcedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: commandTimeout
                );

                // 첫 번째 결과셋 → TParameter에 자동 매핑
                var firstResults = await multi.ReadAsync<dynamic>();
                var firstResult = firstResults?.FirstOrDefault();
                if (firstResult != null)
                {
                    _resultMapper.MapResultToParameter(parameter, firstResult);
                }

                // 두 번째 결과셋 → TResult 컬렉션으로 반환
                var secondResults = await multi.ReadAsync<TResult>();

                // OUTPUT 파라미터 역매핑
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

        /// <summary>
        /// 프로시저 이름을 명시적으로 지정하여 다중 결과셋을 처리합니다.
        /// 첫 번째 결과셋은 TParameter에 자동 매핑하고, 두 번째 결과셋은 TResult 컬렉션으로 반환합니다.
        /// </summary>
        /// <typeparam name="TParameter">파라미터 타입 (ProcedureParameter 상속 필수)</typeparam>
        /// <typeparam name="TResult">두 번째 결과셋의 타입 (class 타입)</typeparam>
        /// <param name="procedureName">실행할 프로시저의 전체 이름 (스키마 포함 가능)</param>
        /// <param name="parameter">입력 파라미터 및 첫 번째 결과를 받을 객체</param>
        /// <param name="cancellationToken">취소 토큰</param>
        /// <returns>두 번째 결과셋 (TResult 컬렉션)</returns>
        /// <remarks>
        /// 이 메서드는 [Procedure] 어트리뷰트나 네이밍 규칙을 무시하고
        /// 명시적으로 지정한 프로시저를 실행합니다.
        /// 
        /// 사용 예시:
        /// <code>
        /// var param = new GetUserWithOrdersParams { UserId = 123 };
        /// var orders = await executor.ExecuteWithAdditionalResultAsync&lt;GetUserWithOrdersParams, OrderDto&gt;(
        ///     "dbo.usp_GetUserWithOrders", 
        ///     param
        /// );
        /// Console.WriteLine(param.UserName);  // 첫 번째 결과
        /// foreach (var order in orders) { }  // 두 번째 결과
        /// </code>
        /// </remarks>
        /// <exception cref="ProcedureExecutionException">프로시저 실행 실패 시</exception>
        public async Task<IEnumerable<TResult>> ExecuteWithAdditionalResultAsync<TParameter, TResult>(
            string procedureName,
            TParameter parameter,
            CancellationToken cancellationToken = default)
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

                using var multi = await connection.QueryMultipleAsync(
                    procedureName,
                    dynamicParams,
                    commandType: CommandType.StoredProcedure,
                    commandTimeout: commandTimeout
                );

                // 첫 번째 결과셋 → TParameter에 자동 매핑
                var firstResults = await multi.ReadAsync<dynamic>();
                var firstResult = firstResults?.FirstOrDefault();
                if (firstResult != null)
                {
                    _resultMapper.MapResultToParameter(parameter, firstResult);
                }

                // 두 번째 결과셋 → TResult 컬렉션으로 반환
                var secondResults = await multi.ReadAsync<TResult>();

                // OUTPUT 파라미터 역매핑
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
        public async Task<DataTable> ExecuteAsync(
            string procedureName,
            Dictionary<string, object?>? parameters = null,
            CancellationToken cancellationToken = default)
        {
            var stopwatch = Stopwatch.StartNew();

            try
            {
                var dynamicParams = _dictParamBuilder.Build(parameters);

                LogProcedureExecution(procedureName, "ExecuteDynamic");

                using var connection = _connectionFactory.CreateConnection();
                using var reader = await connection.ExecuteReaderAsync(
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
        public async Task<IEnumerable<TResult>> ExecuteAsync<TResult>(
            string procedureName,
            Dictionary<string, object?>? parameters = null,
            CancellationToken cancellationToken = default)
            where TResult : class
        {
            var stopwatch = Stopwatch.StartNew();

            try
            {
                var dynamicParams = _dictParamBuilder.Build(parameters);

                LogProcedureExecution(procedureName, "ExecuteDynamicTyped");

                using var connection = _connectionFactory.CreateConnection();
                var results = await connection.QueryAsync<TResult>(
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
        public async Task<int> ExecuteNonQueryAsync(
            string procedureName,
            Dictionary<string, object?>? parameters = null,
            CancellationToken cancellationToken = default)
        {
            var stopwatch = Stopwatch.StartNew();

            try
            {
                var dynamicParams = _dictParamBuilder.Build(parameters);

                LogProcedureExecution(procedureName, "ExecuteNonQueryDynamic");

                using var connection = _connectionFactory.CreateConnection();
                var affectedRows = await connection.ExecuteAsync(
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
        public async Task<T?> ExecuteScalarAsync<T>(
            string procedureName,
            Dictionary<string, object?>? parameters = null,
            CancellationToken cancellationToken = default)
        {
            var stopwatch = Stopwatch.StartNew();

            try
            {
                var dynamicParams = _dictParamBuilder.Build(parameters);

                LogProcedureExecution(procedureName, "ExecuteScalarDynamic");

                using var connection = _connectionFactory.CreateConnection();
                var value = await connection.ExecuteScalarAsync<T>(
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
        public async Task<DynamicProcedureResult> ExecuteWithOutputAsync(
            string procedureName,
            Dictionary<string, object?> parameters,
            IEnumerable<string>? outputParameterNames = null,
            bool includeReturnValue = false,
            CancellationToken cancellationToken = default)
        {
            var stopwatch = Stopwatch.StartNew();
            var result = new DynamicProcedureResult();

            try
            {
                var dynamicParams = _dictParamBuilder.Build(parameters, outputParameterNames, includeReturnValue);

                LogProcedureExecution(procedureName, "ExecuteWithOutputDynamic");

                using var connection = _connectionFactory.CreateConnection();
                using var reader = await connection.ExecuteReaderAsync(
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

