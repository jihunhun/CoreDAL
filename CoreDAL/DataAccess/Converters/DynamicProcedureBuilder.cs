using System;
using System.Data;
using Dapper;
using CoreDAL.DataAccess.Base;
using CoreDAL.DataAccess.Enums;
using CoreDAL.DataAccess.Exceptions;
using CoreDAL.DataAccess.Registry;
using Microsoft.Extensions.Logging;

namespace CoreDAL.DataAccess.Converters
{
    /// <summary>
    /// ProcedureParameter를 DynamicParameters로 변환하는 빌더
    /// </summary>
    public class DynamicProcedureBuilder
    {
        private readonly ProcedureRegistry _registry;
        private readonly DatabaseType _databaseType;
        private readonly ILogger<DynamicProcedureBuilder>? _logger;
        private readonly bool? _enableLogging;

        public DynamicProcedureBuilder(ProcedureRegistry registry, DatabaseType databaseType = DatabaseType.SqlServer
                                    , ILogger<DynamicProcedureBuilder>? logger = null, bool? enableLogging = null)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _databaseType = databaseType;
            _logger = logger;
            _enableLogging = enableLogging;
        }

        /// <summary>
        /// ProcedureParameter를 DynamicParameters로 변환
        /// </summary>
        public DynamicParameters BuildParameters<TParameter>(TParameter parameter)
            where TParameter : ProcedureParameter
        {
            // 조건부 로깅
            if ((_enableLogging ?? false) && _logger != null)
            {
                _logger.LogDebug($"[DapperExtension] BuildParameters called for type: {typeof(TParameter).Name}");
            }

            if (parameter == null)
                throw new ArgumentNullException(nameof(parameter));

            // 유효성 검증
            var validationResult = parameter.Validate();
            if (!validationResult.IsValid)
            {
                throw new ProcedureParameterException(
                    $"Parameter validation failed: {string.Join(", ", validationResult.Errors)}");
            }

            var metadata = _registry.GetMetadata<TParameter>();

            if ((_enableLogging ?? false) && _logger != null)
            {
                _logger.LogDebug($"[DapperExtension] Metadata retrieved. Parameter count: {metadata.Parameters.Count}");
            }

            var dynamicParams = new DynamicParameters();

            // 파라미터 추가
            foreach (var paramMetadata in metadata.Parameters)
            {
                var value = paramMetadata.GetValue(parameter);

                // 필수 파라미터 검증
                if (paramMetadata.IsRequired && value == null)
                {
                    throw new ProcedureParameterException(
                        metadata.FullProcedureName,
                        paramMetadata.ParameterName,
                        $"Required parameter cannot be null. Please provide a value for this parameter before calling the stored procedure. " +
                        $"Property: {paramMetadata.PropertyInfo.Name}");
                }

                // 파라미터 방향 변환
                var direction = ConvertDirection(paramMetadata.Direction);

                // 데이터베이스 타입에 따라 파라미터 이름 변환
                var paramName = ConvertParameterNameForDatabase(paramMetadata.ParameterName, _databaseType);

                // 조건부 로깅
                if ((_enableLogging ?? false) && _logger != null)
                {
                    _logger.LogDebug($"[DapperExtension] Adding parameter: {paramName} = {value ?? "NULL"} (Original: {paramMetadata.ParameterName}, Property: {paramMetadata.PropertyInfo.Name})");
                }

                // DynamicParameters에 추가
                dynamicParams.Add(
                    paramName,
                    value,
                    paramMetadata.DbType,
                    direction,
                    paramMetadata.Size,
                    paramMetadata.Precision,
                    paramMetadata.Scale
                );
            }

            // RETURN VALUE 추가
            if (metadata.ReturnValueProperty != null)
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
        /// DynamicParameters에서 OUTPUT/RETURN 값을 파라미터 객체로 역매핑
        /// </summary>
        public void MapOutputParameters<TParameter>(TParameter parameter, DynamicParameters dynamicParams)
            where TParameter : ProcedureParameter
        {
            if (parameter == null || dynamicParams == null)
                return;

            var metadata = _registry.GetMetadata<TParameter>();

            // OUTPUT 파라미터 매핑
            foreach (var outputParam in metadata.OutputParameters)
            {
                try
                {
                    var value = dynamicParams.Get<object>(outputParam.ParameterName);
                    if (value != null && value != DBNull.Value)
                    {
                        // 타입 변환
                        var convertedValue = Convert.ChangeType(value,
                            Nullable.GetUnderlyingType(outputParam.PropertyInfo.PropertyType) ??
                            outputParam.PropertyInfo.PropertyType);

                        outputParam.SetValue(parameter, convertedValue);
                    }
                }
                catch (Exception ex)
                {
                    throw new ProcedureParameterException(
                        metadata.FullProcedureName,
                        outputParam.ParameterName,
                        $"Failed to map output parameter: {ex.Message}",
                        ex);
                }
            }

            // RETURN VALUE 매핑
            if (metadata.ReturnValueProperty != null)
            {
                try
                {
                    var returnValue = dynamicParams.Get<int>("@RETURN_VALUE");
                    metadata.ReturnValueProperty.SetValue(parameter, returnValue);
                }
                catch (Exception ex)
                {
                    throw new ProcedureParameterException(
                        metadata.FullProcedureName,
                        "@RETURN_VALUE",
                        $"Failed to map return value: {ex.Message}",
                        ex);
                }
            }
        }

        /// <summary>
        /// OUTPUT 파라미터를 Dictionary로 추출
        /// </summary>
        public System.Collections.Generic.Dictionary<string, object?> ExtractOutputParameters(
            ProcedureMetadata metadata,
            DynamicParameters dynamicParams)
        {
            var outputs = new System.Collections.Generic.Dictionary<string, object?>();

            foreach (var outputParam in metadata.OutputParameters)
            {
                try
                {
                    var value = dynamicParams.Get<object>(outputParam.ParameterName);
                    outputs[outputParam.ParameterName] = value == DBNull.Value ? null : value;
                }
                catch
                {
                    outputs[outputParam.ParameterName] = null;
                }
            }

            return outputs;
        }

        /// <summary>
        /// RETURN VALUE 추출
        /// </summary>
        public int? ExtractReturnValue(ProcedureMetadata metadata, DynamicParameters dynamicParams)
        {
            if (metadata.ReturnValueProperty == null)
                return null;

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
        /// ProcedureParameterDirection을 ParameterDirection으로 변환
        /// </summary>
        private static ParameterDirection ConvertDirection(ProcedureParameterDirection direction)
        {
            return direction switch
            {
                ProcedureParameterDirection.Input => ParameterDirection.Input,
                ProcedureParameterDirection.Output => ParameterDirection.Output,
                ProcedureParameterDirection.InputOutput => ParameterDirection.InputOutput,
                ProcedureParameterDirection.ReturnValue => ParameterDirection.ReturnValue,
                _ => ParameterDirection.Input
            };
        }

        /// <summary>
        /// 데이터베이스 타입에 따라 파라미터 이름의 접두사를 변환
        /// SQL Server: @ParamName
        /// Oracle: :ParamName 또는 ParamName (Dapper가 자동 처리)
        /// </summary>
        private static string ConvertParameterNameForDatabase(string parameterName, DatabaseType databaseType)
        {
            if (string.IsNullOrWhiteSpace(parameterName))
            {
                return parameterName;
            }

            // 특수 케이스: @RETURN_VALUE는 모든 DB에서 동일
            if (parameterName == "@RETURN_VALUE")
            {
                return parameterName;
            }

            switch (databaseType)
            {
                case DatabaseType.SqlServer:
                    // SQL Server는 @ 접두사 사용
                    // 이미 @ 또는 :로 시작하면 @로 통일
                    if (parameterName.StartsWith(":"))
                    {
                        return "@" + parameterName.Substring(1);
                    }
                    return parameterName.StartsWith("@") ? parameterName : $"@{parameterName}";

                case DatabaseType.Oracle:
                    // Oracle은 : 접두사 사용 (Dapper는 : 또는 접두사 없이도 작동)
                    // Dapper의 Oracle 구현은 파라미터 이름에서 접두사를 자동 처리하므로
                    // @ 또는 :로 시작하면 제거
                    if (parameterName.StartsWith("@") || parameterName.StartsWith(":"))
                    {
                        return parameterName.Substring(1);
                    }
                    return parameterName;

                default:
                    // 기본값은 그대로 사용
                    return parameterName;
            }
        }
    }
}
