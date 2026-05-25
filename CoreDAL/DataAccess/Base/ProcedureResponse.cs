using System;
using System.Collections.Generic;
using System.Linq;

namespace CoreDAL.DataAccess.Base
{
    /// <summary>
    /// 프로시저 실행 결과를 담는 응답 클래스
    /// TResult는 순수 POCO 클래스 (상속/Attribute 불필요)
    /// </summary>
    /// <typeparam name="TResult">결과 모델 타입</typeparam>
    public class ProcedureResponse<TResult> where TResult : class
    {
        /// <summary>
        /// 프로시저 결과 데이터
        /// </summary>
        public IEnumerable<TResult>? Data { get; set; }

        /// <summary>
        /// OUTPUT 파라미터 값들
        /// Key: 파라미터 이름, Value: 파라미터 값
        /// </summary>
        public Dictionary<string, object?> OutputParameters { get; set; } = new();

        /// <summary>
        /// RETURN VALUE (프로시저의 반환 코드)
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

        /// <summary>
        /// 첫 번째 결과 반환
        /// </summary>
        public TResult? FirstOrDefault() => Data?.FirstOrDefault();

        /// <summary>
        /// 첫 번째 결과 반환 (없으면 예외)
        /// </summary>
        public TResult First() => Data?.First() ??
            throw new InvalidOperationException("No data returned from procedure");

        /// <summary>
        /// OUTPUT 파라미터 값 가져오기 (타입 변환)
        /// </summary>
        public T? GetOutputValue<T>(string parameterName)
        {
            if (OutputParameters.TryGetValue(parameterName, out var value) && value != null)
            {
                try
                {
                    return (T)Convert.ChangeType(value, typeof(T));
                }
                catch
                {
                    return default;
                }
            }
            return default;
        }

        /// <summary>
        /// 결과 데이터가 있는지 확인
        /// </summary>
        public bool HasData => Data?.Any() ?? false;

        /// <summary>
        /// 결과 개수
        /// </summary>
        public int Count => Data?.Count() ?? 0;
    }

    /// <summary>
    /// 페이징된 프로시저 결과
    /// </summary>
    public class PagedProcedureResult<T> where T : class
    {
        public IEnumerable<T> Items { get; set; } = new List<T>();
        public int TotalCount { get; set; }
        public int PageNumber { get; set; }
        public int PageSize { get; set; }

        public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
        public bool HasPreviousPage => PageNumber > 1;
        public bool HasNextPage => PageNumber < TotalPages;
        public int FirstItemIndex => (PageNumber - 1) * PageSize + 1;
        public int LastItemIndex => Math.Min(PageNumber * PageSize, TotalCount);
    }

    /// <summary>
    /// 스칼라 값 결과
    /// </summary>
    public class ProcedureScalarResult<T>
    {
        public T? Value { get; set; }
        public Dictionary<string, object?> OutputParameters { get; set; } = new();
        public int? ReturnValue { get; set; }
        public bool IsSuccess { get; set; }
        public string? ErrorMessage { get; set; }

        public TOutput? GetOutputValue<TOutput>(string parameterName)
        {
            if (OutputParameters.TryGetValue(parameterName, out var value) && value != null)
            {
                return (TOutput)Convert.ChangeType(value, typeof(TOutput));
            }
            return default;
        }
    }
}
