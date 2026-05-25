using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CoreDAL.DataAccess.Base;
using CoreDAL.DataAccess.Registry;
using Microsoft.Extensions.Logging;

namespace CoreDAL.DataAccess.Converters
{
    /// <summary>
    /// SELECT 결과를 ProcedureParameter 객체에 자동 매핑하는 클래스
    /// TParameter 단일 제네릭 실행 방식(ExecuteAsync&lt;TParameter&gt;)에서 사용됩니다.
    /// </summary>
    /// <remarks>
    /// 이 클래스는 프로시저 실행 결과를 파라미터 객체에 역매핑하는 핵심 기능을 제공합니다.
    /// 
    /// 매핑 프로세스:
    /// 1. ProcedureRegistry에서 메타데이터 조회 (ResultProperties)
    /// 2. 프로시저 결과의 각 컬럼을 프로퍼티와 이름으로 매칭 (대소문자 무시)
    /// 3. 타입 변환 후 프로퍼티에 값 설정
    /// 4. 실패 시 경고 로그 출력 (매핑 중단은 하지 않음)
    /// 
    /// 지원되는 기능:
    /// - Nullable 타입 자동 처리
    /// - DBNull.Value → null 변환
    /// - 타입 자동 변환 (Convert.ChangeType)
    /// - 실패한 컬럼 건너뛰기 (다른 컬럼 매핑 계속)
    /// </remarks>
    public class ResultMapper
    {
        private readonly ProcedureRegistry _registry;
        private readonly ILogger<ResultMapper>? _logger;

        /// <summary>
        /// ResultMapper 생성자
        /// </summary>
        /// <param name="registry">프로시저 메타데이터 레지스트리</param>
        /// <param name="logger">로거 (선택사항)</param>
        public ResultMapper(ProcedureRegistry registry, ILogger<ResultMapper>? logger = null)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _logger = logger;
        }

        /// <summary>
        /// SELECT 결과의 첫 번째 행을 TParameter 객체에 매핑합니다.
        /// </summary>
        /// <typeparam name="TParameter">파라미터 타입 (ProcedureParameter 상속 필수)</typeparam>
        /// <param name="parameter">매핑할 파라미터 객체 (입력 파라미터가 설정된 상태)</param>
        /// <param name="firstResult">프로시저 실행 결과의 첫 번째 행 (dynamic 타입)</param>
        /// <remarks>
        /// 동작 방식:
        /// - parameter나 firstResult가 null이면 아무 작업도 하지 않음
        /// - metadata.ResultProperties에 등록된 모든 프로퍼티를 순회
        /// - 결과 객체에서 같은 이름의 컬럼을 찾아 값을 복사
        /// - 타입이 다르면 자동 변환 시도
        /// - 실패한 프로퍼티는 경고 로그만 출력하고 다음 프로퍼티 계속 처리
        /// 
        /// 예시:
        /// <code>
        /// var param = new GetUserParams { UserId = 123 };
        /// var results = await connection.QueryAsync&lt;dynamic&gt;(...);
        /// var firstResult = results.FirstOrDefault();
        /// _resultMapper.MapResultToParameter(param, firstResult);
        /// // 이제 param.UserName, param.Email 등에 값이 설정됨
        /// </code>
        /// </remarks>
        public void MapResultToParameter<TParameter>(TParameter parameter, object? firstResult)
            where TParameter : ProcedureParameter
        {
            if (parameter == null || firstResult == null)
                return;

            var metadata = _registry.GetMetadata<TParameter>();

            // Dapper의 QueryAsync<dynamic>은 DapperRow를 반환하며,
            // DapperRow는 IDictionary<string, object>를 구현함
            // Reflection으로 프로퍼티를 찾을 수 없으므로 Dictionary 방식으로 접근
            var resultDict = firstResult as IDictionary<string, object>;
            if (resultDict == null)
            {
                _logger?.LogWarning(
                    "Result object is not IDictionary<string, object>. Type: {ResultType}",
                    firstResult.GetType().Name);
                return;
            }

            foreach (var resultProp in metadata.ResultProperties)
            {
                try
                {
                    // Dictionary에서 대소문자 무시하고 키 찾기
                    var key = resultDict.Keys.FirstOrDefault(k =>
                        string.Equals(k, resultProp.ColumnName, StringComparison.OrdinalIgnoreCase));

                    if (key != null && resultDict.TryGetValue(key, out var value))
                    {
                        if (value != null && value != DBNull.Value)
                        {
                            // Nullable<T> 타입인 경우 underlying 타입 추출
                            // 예: int? → int
                            var targetType = Nullable.GetUnderlyingType(resultProp.PropertyInfo.PropertyType)
                                ?? resultProp.PropertyInfo.PropertyType;

                            try
                            {
                                // 기본 타입 변환 시도 (int → long, string → int 등)
                                var convertedValue = Convert.ChangeType(value, targetType);
                                resultProp.SetValue(parameter, convertedValue);
                            }
                            catch (InvalidCastException)
                            {
                                // Convert.ChangeType 실패 시 타입이 이미 일치하는지 확인
                                // 예: dynamic에서 가져온 값이 이미 정확한 타입인 경우
                                if (value.GetType() == targetType || value.GetType() == resultProp.PropertyInfo.PropertyType)
                                {
                                    resultProp.SetValue(parameter, value);
                                }
                                else
                                {
                                    throw; // 타입 불일치, 외부 catch로 전파
                                }
                            }
                        }
                        else
                        {
                            // DB의 NULL 값 처리
                            // nullable 타입(int?, string 등)에만 null 설정
                            // non-nullable 값 타입(int, bool 등)은 건너뜀
                            if (!resultProp.PropertyInfo.PropertyType.IsValueType ||
                                Nullable.GetUnderlyingType(resultProp.PropertyInfo.PropertyType) != null)
                            {
                                resultProp.SetValue(parameter, null);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    // 개별 컬럼 매핑 실패 시 경고만 출력하고 계속 진행
                    // 전체 매핑 프로세스를 중단하지 않음
                    _logger?.LogWarning(ex,
                        "Failed to map result column '{ColumnName}' to property '{PropertyName}'. Error: {ErrorMessage}",
                        resultProp.ColumnName, resultProp.PropertyInfo.Name, ex.Message);
                }
            }
        }
    }
}
