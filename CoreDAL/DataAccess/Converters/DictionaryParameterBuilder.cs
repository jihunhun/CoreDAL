using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Dapper;
using CoreDAL.DataAccess.Enums;

namespace CoreDAL.DataAccess.Converters
{
    /// <summary>
    /// Dictionary를 Dapper DynamicParameters로 변환하는 빌더
    /// </summary>
    /// <remarks>
    /// 이 클래스는 모델 없이 Dictionary로 프로시저를 호출할 때 사용됩니다.
    /// 
    /// 주요 기능:
    /// - Dictionary를 DynamicParameters로 변환
    /// - OUTPUT 파라미터 방향 설정
    /// - 데이터베이스 타입별 파라미터 접두사 처리 (SQL Server: @, Oracle: 접두사 없음)
    /// - OUTPUT 파라미터 값 추출
    /// 
    /// 사용 예시:
    /// <code>
    /// var builder = new DictionaryParameterBuilder(DatabaseType.SqlServer);
    /// var dict = new Dictionary&lt;string, object?&gt; { ["UserId"] = 123 };
    /// var dynamicParams = builder.Build(dict, outputParameterNames: new[] { "TotalCount" });
    /// </code>
    /// </remarks>
    public class DictionaryParameterBuilder
    {
        private readonly DatabaseType _databaseType;

        /// <summary>
        /// DictionaryParameterBuilder 생성자
        /// </summary>
        /// <param name="databaseType">대상 데이터베이스 타입</param>
        public DictionaryParameterBuilder(DatabaseType databaseType = DatabaseType.SqlServer)
        {
            _databaseType = databaseType;
        }

        /// <summary>
        /// Dictionary를 DynamicParameters로 변환
        /// </summary>
        /// <param name="parameters">파라미터 Dictionary (키: 파라미터 이름, 값: 파라미터 값)</param>
        /// <param name="outputParameterNames">OUTPUT 파라미터 이름 목록 (InputOutput으로 처리됨)</param>
        /// <param name="includeReturnValue">RETURN VALUE 파라미터 포함 여부</param>
        /// <returns>Dapper DynamicParameters 객체</returns>
        public DynamicParameters Build(
            Dictionary<string, object?>? parameters,
            IEnumerable<string>? outputParameterNames = null,
            bool includeReturnValue = false)
        {
            var dynamicParams = new DynamicParameters();

            if (parameters == null)
                return dynamicParams;

            var outputNames = outputParameterNames?
                .ToHashSet(StringComparer.OrdinalIgnoreCase)
                ?? new HashSet<string>();

            foreach (var kvp in parameters)
            {
                var paramName = EnsureParameterPrefix(kvp.Key);
                var direction = outputNames.Contains(kvp.Key)
                    ? ParameterDirection.InputOutput
                    : ParameterDirection.Input;

                dynamicParams.Add(paramName, kvp.Value, direction: direction);
            }

            // OUTPUT 전용 파라미터 추가 (입력에 없는 경우)
            foreach (var outputName in outputNames)
            {
                if (!parameters.ContainsKey(outputName))
                {
                    var paramName = EnsureParameterPrefix(outputName);
                    dynamicParams.Add(paramName, null, direction: ParameterDirection.Output);
                }
            }

            // RETURN VALUE 추가
            if (includeReturnValue)
            {
                dynamicParams.Add(
                    "@RETURN_VALUE",
                    dbType: DbType.Int32,
                    direction: ParameterDirection.ReturnValue
                );
            }

            return dynamicParams;
        }

        /// <summary>
        /// DynamicParameters에서 OUTPUT 파라미터 값 추출
        /// </summary>
        /// <param name="dynamicParams">실행 후 DynamicParameters</param>
        /// <param name="outputParameterNames">OUTPUT 파라미터 이름 목록</param>
        /// <returns>OUTPUT 파라미터 Dictionary (키: 파라미터 이름, 값: 파라미터 값)</returns>
        public Dictionary<string, object?> ExtractOutputParameters(
            DynamicParameters dynamicParams,
            IEnumerable<string>? outputParameterNames)
        {
            var outputs = new Dictionary<string, object?>();

            if (outputParameterNames == null)
                return outputs;

            foreach (var name in outputParameterNames)
            {
                var paramName = EnsureParameterPrefix(name);
                try
                {
                    var value = dynamicParams.Get<object>(paramName);
                    outputs[name] = value == DBNull.Value ? null : value;
                }
                catch
                {
                    outputs[name] = null;
                }
            }

            return outputs;
        }

        /// <summary>
        /// DynamicParameters에서 RETURN VALUE 추출
        /// </summary>
        /// <param name="dynamicParams">실행 후 DynamicParameters</param>
        /// <returns>RETURN VALUE (없으면 null)</returns>
        public int? ExtractReturnValue(DynamicParameters dynamicParams)
        {
            try
            {
                return dynamicParams.Get<int>("@RETURN_VALUE");
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 데이터베이스 타입에 따라 파라미터 이름의 접두사를 변환
        /// </summary>
        private string EnsureParameterPrefix(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return name;

            return _databaseType switch
            {
                DatabaseType.SqlServer => name.StartsWith("@") ? name : $"@{name}",
                DatabaseType.Oracle => name.StartsWith("@") || name.StartsWith(":")
                    ? name.TrimStart('@', ':')
                    : name,
                _ => name.StartsWith("@") ? name : $"@{name}"
            };
        }
    }
}
