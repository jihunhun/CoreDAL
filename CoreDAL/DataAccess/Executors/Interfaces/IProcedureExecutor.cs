using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;

using CoreDAL.DataAccess.Base;

namespace CoreDAL.DataAccess.Executors
{
    /// <summary>
    /// 프로시저 실행자 인터페이스 (비제네릭 오버로드 제거 버전)
    /// </summary>
    public interface IProcedureExecutor
    {
        /// <summary>프로시저 실행 및 결과 반환</summary>
        Task<IEnumerable<TResult>> ExecuteAsync<TResult, TParameter>(
            TParameter parameter,
            CancellationToken cancellationToken = default)
            where TResult : class
            where TParameter : ProcedureParameter;

        /// <summary>프로시저 실행 및 결과 반환 (프로시저 이름 명시)</summary>
        Task<IEnumerable<TResult>> ExecuteAsync<TResult, TParameter>(
            string procedureName,
            TParameter parameter,
            CancellationToken cancellationToken = default)
            where TResult : class
            where TParameter : ProcedureParameter;

        /// <summary>프로시저 실행 및 OUTPUT 파라미터 포함 응답 반환</summary>
        Task<ProcedureResponse<TResult>> ExecuteWithOutputAsync<TResult, TParameter>(
            TParameter parameter,
            CancellationToken cancellationToken = default)
            where TResult : class
            where TParameter : ProcedureParameter;

        /// <summary>프로시저 실행 및 OUTPUT 파라미터 포함 응답 반환 (프로시저 이름 명시)</summary>
        Task<ProcedureResponse<TResult>> ExecuteWithOutputAsync<TResult, TParameter>(
            string procedureName,
            TParameter parameter,
            CancellationToken cancellationToken = default)
            where TResult : class
            where TParameter : ProcedureParameter;

        /// <summary>페이징 프로시저 실행</summary>
        Task<PagedProcedureResult<TResult>> ExecutePagedAsync<TResult, TParameter>(
            TParameter parameter,
            CancellationToken cancellationToken = default)
            where TResult : class
            where TParameter : PagedProcedureParameter;

        /// <summary>페이징 프로시저 실행 (프로시저 이름 명시)</summary>
        Task<PagedProcedureResult<TResult>> ExecutePagedAsync<TResult, TParameter>(
            string procedureName,
            TParameter parameter,
            CancellationToken cancellationToken = default)
            where TResult : class
            where TParameter : PagedProcedureParameter;

        /// <summary>스칼라 값 반환 프로시저 실행</summary>
        Task<ProcedureScalarResult<T>> ExecuteScalarAsync<T, TParameter>(
            TParameter parameter,
            CancellationToken cancellationToken = default)
            where TParameter : ProcedureParameter;

        /// <summary>스칼라 값 반환 프로시저 실행 (프로시저 이름 명시)</summary>
        Task<ProcedureScalarResult<T>> ExecuteScalarAsync<T, TParameter>(
            string procedureName,
            TParameter parameter,
            CancellationToken cancellationToken = default)
            where TParameter : ProcedureParameter;

        /// <summary>결과 없는 프로시저 실행 (INSERT/UPDATE/DELETE 등)</summary>
        Task<int> ExecuteNonQueryAsync<TParameter>(
            TParameter parameter,
            CancellationToken cancellationToken = default)
            where TParameter : ProcedureParameter;

        /// <summary>결과 없는 프로시저 실행 (INSERT/UPDATE/DELETE 등) (프로시저 이름 명시)</summary>
        Task<int> ExecuteNonQueryAsync<TParameter>(
            string procedureName,
            TParameter parameter,
            CancellationToken cancellationToken = default)
            where TParameter : ProcedureParameter;

        /// <summary>다중 결과 집합(2개) 반환 프로시저 실행</summary>
        Task<(IEnumerable<T1>, IEnumerable<T2>)> ExecuteMultipleAsync<T1, T2, TParameter>(
            TParameter parameter,
            CancellationToken cancellationToken = default)
            where T1 : class
            where T2 : class
            where TParameter : ProcedureParameter;

        /// <summary>다중 결과 집합(2개) 반환 프로시저 실행 (프로시저 이름 명시)</summary>
        Task<(IEnumerable<T1>, IEnumerable<T2>)> ExecuteMultipleAsync<T1, T2, TParameter>(
            string procedureName,
            TParameter parameter,
            CancellationToken cancellationToken = default)
            where T1 : class
            where T2 : class
            where TParameter : ProcedureParameter;

        /// <summary>다중 결과 집합(3개) 반환 프로시저 실행</summary>
        Task<(IEnumerable<T1>, IEnumerable<T2>, IEnumerable<T3>)> ExecuteMultipleAsync<T1, T2, T3, TParameter>(
            TParameter parameter,
            CancellationToken cancellationToken = default)
            where T1 : class
            where T2 : class
            where T3 : class
            where TParameter : ProcedureParameter;

        /// <summary>다중 결과 집합(3개) 반환 프로시저 실행 (프로시저 이름 명시)</summary>
        Task<(IEnumerable<T1>, IEnumerable<T2>, IEnumerable<T3>)> ExecuteMultipleAsync<T1, T2, T3, TParameter>(
            string procedureName,
            TParameter parameter,
            CancellationToken cancellationToken = default)
            where T1 : class
            where T2 : class
            where T3 : class
            where TParameter : ProcedureParameter;

        // =====================================================
        // TParameter 단일 제네릭 오버로드
        // =====================================================

        /// <summary>프로시저 실행 (결과를 TParameter에 자동 매핑)</summary>
        Task ExecuteAsync<TParameter>(
            TParameter parameter,
            CancellationToken cancellationToken = default)
            where TParameter : ProcedureParameter;

        /// <summary>프로시저 실행 (프로시저 이름 명시, 결과 자동 매핑)</summary>
        Task ExecuteAsync<TParameter>(
            string procedureName,
            TParameter parameter,
            CancellationToken cancellationToken = default)
            where TParameter : ProcedureParameter;

        /// <summary>다중 결과 매핑 (첫 번째 결과셋은 TParameter에, 두 번째 결과셋은 TResult로 반환)</summary>
        Task<IEnumerable<TResult>> ExecuteWithAdditionalResultAsync<TParameter, TResult>(
            TParameter parameter,
            CancellationToken cancellationToken = default)
            where TParameter : ProcedureParameter
            where TResult : class;

        /// <summary>다중 결과 매핑 (프로시저 이름 명시)</summary>
        Task<IEnumerable<TResult>> ExecuteWithAdditionalResultAsync<TParameter, TResult>(
            string procedureName,
            TParameter parameter,
            CancellationToken cancellationToken = default)
            where TParameter : ProcedureParameter
            where TResult : class;

        // =====================================================
        // Dictionary 파라미터 동적 메서드 (모델 없이 사용)
        // =====================================================

        /// <summary>
        /// 프로시저 실행 및 DataTable 반환 (Dictionary 파라미터)
        /// </summary>
        /// <param name="procedureName">프로시저 이름</param>
        /// <param name="parameters">파라미터 Dictionary (키: 파라미터 이름, 값: 파라미터 값)</param>
        /// <param name="cancellationToken">취소 토큰</param>
        /// <returns>결과 DataTable</returns>
        Task<DataTable> ExecuteAsync(
            string procedureName,
            Dictionary<string, object?>? parameters = null,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// 프로시저 실행 및 TResult 컬렉션 반환 (Dictionary 파라미터)
        /// </summary>
        /// <typeparam name="TResult">결과 타입</typeparam>
        /// <param name="procedureName">프로시저 이름</param>
        /// <param name="parameters">파라미터 Dictionary</param>
        /// <param name="cancellationToken">취소 토큰</param>
        /// <returns>TResult 컬렉션</returns>
        Task<IEnumerable<TResult>> ExecuteAsync<TResult>(
            string procedureName,
            Dictionary<string, object?>? parameters = null,
            CancellationToken cancellationToken = default)
            where TResult : class;

        /// <summary>
        /// 결과 없는 프로시저 실행 (Dictionary 파라미터)
        /// </summary>
        /// <param name="procedureName">프로시저 이름</param>
        /// <param name="parameters">파라미터 Dictionary</param>
        /// <param name="cancellationToken">취소 토큰</param>
        /// <returns>영향받은 행 수</returns>
        Task<int> ExecuteNonQueryAsync(
            string procedureName,
            Dictionary<string, object?>? parameters = null,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// 스칼라 값 반환 프로시저 실행 (Dictionary 파라미터)
        /// </summary>
        /// <typeparam name="T">스칼라 타입</typeparam>
        /// <param name="procedureName">프로시저 이름</param>
        /// <param name="parameters">파라미터 Dictionary</param>
        /// <param name="cancellationToken">취소 토큰</param>
        /// <returns>스칼라 값</returns>
        Task<T?> ExecuteScalarAsync<T>(
            string procedureName,
            Dictionary<string, object?>? parameters = null,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// OUTPUT 파라미터 포함 프로시저 실행 (Dictionary 파라미터)
        /// </summary>
        /// <param name="procedureName">프로시저 이름</param>
        /// <param name="parameters">파라미터 Dictionary</param>
        /// <param name="outputParameterNames">OUTPUT 파라미터 이름 목록</param>
        /// <param name="includeReturnValue">RETURN VALUE 파라미터 포함 여부</param>
        /// <param name="cancellationToken">취소 토큰</param>
        /// <returns>DynamicProcedureResult (DataTable + OUTPUT 파라미터)</returns>
        Task<DynamicProcedureResult> ExecuteWithOutputAsync(
            string procedureName,
            Dictionary<string, object?> parameters,
            IEnumerable<string>? outputParameterNames = null,
            bool includeReturnValue = false,
            CancellationToken cancellationToken = default);
    }
}

