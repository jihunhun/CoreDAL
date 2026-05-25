using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CoreDAL.DataAccess.Configuration;
using CoreDAL.DataAccess.Attributes;
using CoreDAL.DataAccess.Base;
using CoreDAL.DataAccess.Enums;

namespace CoreDAL.DataAccess.Registry
{
    /// <summary>
    /// 프로시저 레지스트리
    /// 파라미터 타입의 메타데이터를 관리
    /// </summary>
    public class ProcedureRegistry
    {
        private readonly Dictionary<Type, ProcedureMetadata> _cache = new();
        private readonly ProcedureNamingConvention _namingConvention;
        private readonly object _lock = new();

        public ProcedureRegistry(ProcedureNamingConvention namingConvention)
        {
            _namingConvention = namingConvention ?? throw new ArgumentNullException(nameof(namingConvention));
        }

        /// <summary>
        /// 프로시저 메타데이터 가져오기 (캐싱)
        /// </summary>
        public ProcedureMetadata GetMetadata<TParameter>() where TParameter : ProcedureParameter
        {
            return GetMetadata(typeof(TParameter));
        }

        /// <summary>
        /// 프로시저 메타데이터 가져오기 (캐싱)
        /// </summary>
        public ProcedureMetadata GetMetadata(Type parameterType)
        {
            if (!typeof(ProcedureParameter).IsAssignableFrom(parameterType))
            {
                throw new ArgumentException(
                    $"Type '{parameterType.Name}' must inherit from ProcedureParameter",
                    nameof(parameterType));
            }

            // 캐시에서 확인
            if (_cache.TryGetValue(parameterType, out var cachedMetadata))
            {
                return cachedMetadata;
            }

            // 메타데이터 생성 및 캐싱
            lock (_lock)
            {
                // Double-check locking
                if (_cache.TryGetValue(parameterType, out var metadata))
                {
                    return metadata;
                }

                metadata = BuildMetadata(parameterType);
                _cache[parameterType] = metadata;
                return metadata;
            }
        }

        /// <summary>
        /// 메타데이터 빌드 (Reflection)
        /// </summary>
        private ProcedureMetadata BuildMetadata(Type parameterType)
        {
            var metadata = new ProcedureMetadata
            {
                ParameterType = parameterType
            };

            // [Procedure] Attribute 읽기
            var procedureAttr = parameterType.GetCustomAttribute<ProcedureAttribute>();
            if (procedureAttr != null)
            {
                metadata.ProcedureName = procedureAttr.Name ?? _namingConvention.ConvertToProcedureName(parameterType.Name);
                metadata.Schema = procedureAttr.Schema ?? _namingConvention.DefaultSchema;
                metadata.CommandTimeout = procedureAttr.CommandTimeout;
                metadata.Description = procedureAttr.Description;
            }
            else
            {
                // Attribute가 없으면 네이밍 규칙으로 자동 생성
                metadata.ProcedureName = _namingConvention.ConvertToProcedureName(parameterType.Name);
                metadata.Schema = _namingConvention.DefaultSchema;
            }

            // 속성 스캔
            var properties = parameterType.GetProperties(BindingFlags.Public | BindingFlags.Instance);
            foreach (var property in properties)
            {
                // [ProcedureIgnore] 속성은 제외
                if (property.GetCustomAttribute<ProcedureIgnoreAttribute>() != null)
                    continue;

                // [ProcedureReturn] 처리
                var returnAttr = property.GetCustomAttribute<ProcedureReturnAttribute>();
                if (returnAttr != null)
                {
                    metadata.ReturnValueProperty = new ParameterPropertyMetadata
                    {
                        PropertyInfo = property,
                        ParameterName = "@RETURN_VALUE",
                        Direction = ProcedureParameterDirection.ReturnValue,
                        IsReturnValue = true
                    };
                    continue;
                }

                // [ProcedureOutput] 처리
                var outputAttr = property.GetCustomAttribute<ProcedureOutputAttribute>();
                if (outputAttr != null)
                {
                    // OUTPUT 파라미터는 nullable 타입이어야 함
                    ValidateOutputParameterType(property);

                    var outputMetadata = new ParameterPropertyMetadata
                    {
                        PropertyInfo = property,
                        ParameterName = EnsureParameterPrefix(outputAttr.Name ?? property.Name),
                        Direction = ProcedureParameterDirection.Output,
                        Size = outputAttr.Size,
                        DbType = outputAttr.DbType,
                        IsOutput = true
                    };
                    metadata.OutputParameters.Add(outputMetadata);
                    metadata.Parameters.Add(outputMetadata);
                    continue;
                }

                // [ProcedureParam] 처리
                var paramAttr = property.GetCustomAttribute<ProcedureParamAttribute>();
                if (paramAttr != null)
                {
                    // OUTPUT/InputOutput 파라미터는 nullable 타입이어야 함
                    if (paramAttr.Direction == ProcedureParameterDirection.Output ||
                        paramAttr.Direction == ProcedureParameterDirection.InputOutput)
                    {
                        ValidateOutputParameterType(property);
                    }

                    var paramMetadata = new ParameterPropertyMetadata
                    {
                        PropertyInfo = property,
                        ParameterName = EnsureParameterPrefix(paramAttr.Name ?? property.Name),
                        Direction = paramAttr.Direction,
                        Size = paramAttr.Size,
                        DbType = paramAttr.DbType,
                        Precision = paramAttr.Precision,
                        Scale = paramAttr.Scale,
                        IsRequired = paramAttr.IsRequired,
                        IsOutput = paramAttr.Direction == ProcedureParameterDirection.Output ||
                                  paramAttr.Direction == ProcedureParameterDirection.InputOutput
                    };

                    metadata.Parameters.Add(paramMetadata);

                    if (paramMetadata.IsOutput)
                    {
                        metadata.OutputParameters.Add(paramMetadata);
                    }

                    // [Convention 기반 매핑]
                    // [ProcedureParam]이 있는 프로퍼티도 결과 매핑 대상에 추가
                    // 이를 통해 입력으로 전송한 파라미터를 결과로도 받을 수 있음 (양방향 매핑)
                    // 예: @ProductId를 전송하고, SELECT 결과의 ProductId 컬럼을 다시 받아 업데이트
                    metadata.ResultProperties.Add(new ResultPropertyMetadata
                    {
                        PropertyInfo = property,
                        ColumnName = property.Name  // 파라미터명이 아닌 프로퍼티명 사용
                    });
                    continue;
                }

                // [ProcedureResult] 명시적 처리
                // 결과 매핑 전용 프로퍼티 (입력 파라미터로 전송하지 않음)
                // 컬럼명을 명시적으로 지정할 수 있음
                var resultAttr = property.GetCustomAttribute<ProcedureResultAttribute>();
                if (resultAttr != null)
                {
                    metadata.ResultProperties.Add(new ResultPropertyMetadata
                    {
                        PropertyInfo = property,
                        ColumnName = resultAttr.ColumnName ?? property.Name
                    });
                    continue;
                }

                // [Convention 기반 매핑 - 기본 동작]
                // 어트리뷰트가 없는 프로퍼티는 결과 매핑 전용으로 간주
                // (기존 버전에서는 예외를 던졌지만, TParameter 단일 제네릭 지원을 위해 변경됨)
                // 
                // 이 변경으로 인해:
                // - 어트리뷰트 없는 프로퍼티 = 결과 매핑 전용 (새로운 기본 동작)
                // - [ProcedureIgnore]로 명시적 제외 필요
                metadata.ResultProperties.Add(new ResultPropertyMetadata
                {
                    PropertyInfo = property,
                    ColumnName = property.Name
                });
            }

            return metadata;
        }

        /// <summary>
        /// 파라미터 이름에 @ 접두사가 있는지 확인하고 없으면 추가
        /// Oracle의 경우 : 접두사를 사용하지만, 여기서는 표준 @ 사용
        /// (실제 SQL 생성 시 DatabaseType에 따라 변환됨)
        /// </summary>
        private static string EnsureParameterPrefix(string parameterName)
        {
            if (string.IsNullOrWhiteSpace(parameterName))
            {
                throw new ArgumentException("Parameter name cannot be null or empty.", nameof(parameterName));
            }

            parameterName = parameterName.Trim();

            // 이미 @ 또는 : 접두사가 있으면 그대로 사용
            if (parameterName.StartsWith("@") || parameterName.StartsWith(":"))
            {
                return parameterName;
            }

            // 접두사가 없으면 @ 추가
            return $"@{parameterName}";
        }

        /// <summary>
        /// OUTPUT 파라미터의 타입이 nullable인지 검증
        /// </summary>
        private static void ValidateOutputParameterType(PropertyInfo property)
        {
            var propertyType = property.PropertyType;

            // 참조 타입은 기본적으로 nullable
            if (!propertyType.IsValueType)
            {
                return;
            }

            // Nullable<T> 타입인지 확인
            if (Nullable.GetUnderlyingType(propertyType) != null)
            {
                return;
            }

            // Non-nullable 값 타입이면 경고
            throw new InvalidOperationException(
                $"OUTPUT parameter property '{property.Name}' must be a nullable type. " +
                $"Change '{propertyType.Name}' to '{propertyType.Name}?' to allow null values from the database. " +
                $"Example: 'public int? {property.Name} {{ get; set; }}'");
        }

        /// <summary>
        /// 어셈블리에서 모든 ProcedureParameter 타입 등록
        /// </summary>
        public void RegisterFromAssembly(Assembly assembly)
        {
            var parameterTypes = assembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && typeof(ProcedureParameter).IsAssignableFrom(t));

            foreach (var type in parameterTypes)
            {
                GetMetadata(type);
            }
        }

        /// <summary>
        /// 캐시된 메타데이터 개수
        /// </summary>
        public int Count => _cache.Count;

        /// <summary>
        /// 캐시 초기화
        /// </summary>
        public void ClearCache()
        {
            lock (_lock)
            {
                _cache.Clear();
            }
        }
    }
}
