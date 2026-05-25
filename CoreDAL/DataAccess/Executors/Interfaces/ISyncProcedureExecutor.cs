using System.Collections.Generic;
using System.Data;

using CoreDAL.DataAccess.Base;

namespace CoreDAL.DataAccess.Executors
{
    /// <summary>
    /// 동기 프로시저 실행자 인터페이스
    /// </summary>
    public interface ISyncProcedureExecutor
    {
        /// <summary>프로시저 실행 및 결과 반환</summary>
        IEnumerable<TResult> Execute<TResult, TParameter>(TParameter parameter)
            where TResult : class
            where TParameter : ProcedureParameter;

        /// <summary>프로시저 실행 및 결과 반환 (프로시저 이름 명시)</summary>
        IEnumerable<TResult> Execute<TResult, TParameter>(
            string procedureName,
            TParameter parameter)
            where TResult : class
            where TParameter : ProcedureParameter;

        /// <summary>프로시저 실행 및 OUTPUT 파라미터 포함 응답 반환</summary>
        ProcedureResponse<TResult> ExecuteWithOutput<TResult, TParameter>(TParameter parameter)
            where TResult : class
            where TParameter : ProcedureParameter;

        /// <summary>프로시저 실행 및 OUTPUT 파라미터 포함 응답 반환 (프로시저 이름 명시)</summary>
        ProcedureResponse<TResult> ExecuteWithOutput<TResult, TParameter>(
            string procedureName,
            TParameter parameter)
            where TResult : class
            where TParameter : ProcedureParameter;

        /// <summary>페이징 프로시저 실행</summary>
        PagedProcedureResult<TResult> ExecutePaged<TResult, TParameter>(TParameter parameter)
            where TResult : class
            where TParameter : PagedProcedureParameter;

        /// <summary>페이징 프로시저 실행 (프로시저 이름 명시)</summary>
        PagedProcedureResult<TResult> ExecutePaged<TResult, TParameter>(
            string procedureName,
            TParameter parameter)
            where TResult : class
            where TParameter : PagedProcedureParameter;

        /// <summary>스칼라 값 반환 프로시저 실행</summary>
        ProcedureScalarResult<T> ExecuteScalar<T, TParameter>(TParameter parameter)
            where TParameter : ProcedureParameter;

        /// <summary>스칼라 값 반환 프로시저 실행 (프로시저 이름 명시)</summary>
        ProcedureScalarResult<T> ExecuteScalar<T, TParameter>(
            string procedureName,
            TParameter parameter)
            where TParameter : ProcedureParameter;

        /// <summary>결과 없는 프로시저 실행 (INSERT/UPDATE/DELETE 등)</summary>
        int ExecuteNonQuery<TParameter>(TParameter parameter)
            where TParameter : ProcedureParameter;

        /// <summary>결과 없는 프로시저 실행 (INSERT/UPDATE/DELETE 등) (프로시저 이름 명시)</summary>
        int ExecuteNonQuery<TParameter>(
            string procedureName,
            TParameter parameter)
            where TParameter : ProcedureParameter;

        /// <summary>다중 결과 집합(2개) 반환 프로시저 실행</summary>
        (IEnumerable<T1>, IEnumerable<T2>) ExecuteMultiple<T1, T2, TParameter>(TParameter parameter)
            where T1 : class
            where T2 : class
            where TParameter : ProcedureParameter;

        /// <summary>다중 결과 집합(2개) 반환 프로시저 실행 (프로시저 이름 명시)</summary>
        (IEnumerable<T1>, IEnumerable<T2>) ExecuteMultiple<T1, T2, TParameter>(
            string procedureName,
            TParameter parameter)
            where T1 : class
            where T2 : class
            where TParameter : ProcedureParameter;

        /// <summary>다중 결과 집합(3개) 반환 프로시저 실행</summary>
        (IEnumerable<T1>, IEnumerable<T2>, IEnumerable<T3>) ExecuteMultiple<T1, T2, T3, TParameter>(TParameter parameter)
            where T1 : class
            where T2 : class
            where T3 : class
            where TParameter : ProcedureParameter;

        /// <summary>다중 결과 집합(3개) 반환 프로시저 실행 (프로시저 이름 명시)</summary>
        (IEnumerable<T1>, IEnumerable<T2>, IEnumerable<T3>) ExecuteMultiple<T1, T2, T3, TParameter>(
            string procedureName,
            TParameter parameter)
            where T1 : class
            where T2 : class
            where T3 : class
            where TParameter : ProcedureParameter;

        /// <summary>프로시저 실행 (결과를 TParameter에 자동 매핑)</summary>
        void Execute<TParameter>(TParameter parameter)
            where TParameter : ProcedureParameter;

        /// <summary>프로시저 실행 (프로시저 이름 명시, 결과 자동 매핑)</summary>
        void Execute<TParameter>(
            string procedureName,
            TParameter parameter)
            where TParameter : ProcedureParameter;

        /// <summary>다중 결과 매핑 (첫 번째 결과셋은 TParameter에, 두 번째 결과셋은 TResult로 반환)</summary>
        IEnumerable<TResult> ExecuteWithAdditionalResult<TParameter, TResult>(TParameter parameter)
            where TParameter : ProcedureParameter
            where TResult : class;

        /// <summary>다중 결과 매핑 (프로시저 이름 명시)</summary>
        IEnumerable<TResult> ExecuteWithAdditionalResult<TParameter, TResult>(
            string procedureName,
            TParameter parameter)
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
        /// <returns>결과 DataTable</returns>
        DataTable Execute(
            string procedureName,
            Dictionary<string, object?>? parameters = null);

        /// <summary>
        /// 프로시저 실행 및 TResult 컬렉션 반환 (Dictionary 파라미터)
        /// </summary>
        /// <typeparam name="TResult">결과 타입</typeparam>
        /// <param name="procedureName">프로시저 이름</param>
        /// <param name="parameters">파라미터 Dictionary</param>
        /// <returns>TResult 컬렉션</returns>
        IEnumerable<TResult> Execute<TResult>(
            string procedureName,
            Dictionary<string, object?>? parameters = null)
            where TResult : class;

        /// <summary>
        /// 결과 없는 프로시저 실행 (Dictionary 파라미터)
        /// </summary>
        /// <param name="procedureName">프로시저 이름</param>
        /// <param name="parameters">파라미터 Dictionary</param>
        /// <returns>영향받은 행 수</returns>
        int ExecuteNonQuery(
            string procedureName,
            Dictionary<string, object?>? parameters = null);

        /// <summary>
        /// 스칼라 값 반환 프로시저 실행 (Dictionary 파라미터)
        /// </summary>
        /// <typeparam name="T">스칼라 타입</typeparam>
        /// <param name="procedureName">프로시저 이름</param>
        /// <param name="parameters">파라미터 Dictionary</param>
        /// <returns>스칼라 값</returns>
        T? ExecuteScalar<T>(
            string procedureName,
            Dictionary<string, object?>? parameters = null);

        /// <summary>
        /// OUTPUT 파라미터 포함 프로시저 실행 (Dictionary 파라미터)
        /// </summary>
        /// <param name="procedureName">프로시저 이름</param>
        /// <param name="parameters">파라미터 Dictionary</param>
        /// <param name="outputParameterNames">OUTPUT 파라미터 이름 목록</param>
        /// <param name="includeReturnValue">RETURN VALUE 파라미터 포함 여부</param>
        /// <returns>DynamicProcedureResult (DataTable + OUTPUT 파라미터)</returns>
        DynamicProcedureResult ExecuteWithOutput(
            string procedureName,
            Dictionary<string, object?> parameters,
            IEnumerable<string>? outputParameterNames = null,
            bool includeReturnValue = false);
    }
}
