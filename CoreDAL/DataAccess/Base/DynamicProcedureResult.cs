using System.Collections.Generic;
using System.Data;

namespace CoreDAL.DataAccess.Base
{
    /// <summary>
    /// 동적 프로시저 실행 결과
    /// Dictionary 파라미터 + OUTPUT 파라미터와 DataTable 결과를 함께 반환
    /// </summary>
    /// <remarks>
    /// 이 클래스는 모델 없이 Dictionary로 프로시저를 호출할 때 사용됩니다.
    /// OUTPUT 파라미터와 SELECT 결과를 모두 담아 반환합니다.
    /// 
    /// 사용 예시:
    /// <code>
    /// var param = new Dictionary&lt;string, object?&gt; { ["UserId"] = 123, ["PageSize"] = 10 };
    /// var result = await executor.ExecuteWithOutputAsync(
    ///     "usp_GetUserWithPaging", 
    ///     param, 
    ///     outputParameterNames: new[] { "TotalCount" }
    /// );
    /// 
    /// DataTable data = result.Data;
    /// int totalCount = (int)result.OutputParameters["TotalCount"]!;
    /// </code>
    /// </remarks>
    public class DynamicProcedureResult
    {
        /// <summary>
        /// SELECT 결과 (DataTable)
        /// 프로시저가 반환하는 모든 행과 컬럼을 포함합니다.
        /// </summary>
        public DataTable Data { get; set; } = new DataTable();

        /// <summary>
        /// OUTPUT 파라미터 값
        /// 키: 파라미터 이름 (@ 접두사 제외)
        /// 값: 파라미터 값 (DBNull은 null로 변환됨)
        /// </summary>
        public Dictionary<string, object?> OutputParameters { get; set; } = new();

        /// <summary>
        /// RETURN VALUE (프로시저의 RETURN 문 값)
        /// </summary>
        public int? ReturnValue { get; set; }

        /// <summary>
        /// 실행 성공 여부
        /// </summary>
        public bool IsSuccess { get; set; }

        /// <summary>
        /// 에러 메시지 (실패 시)
        /// </summary>
        public string? ErrorMessage { get; set; }

        /// <summary>
        /// 실행 시간 (밀리초)
        /// </summary>
        public double ExecutionTimeMs { get; set; }
    }
}
