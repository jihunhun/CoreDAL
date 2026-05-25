using System;
using System.Reflection;
using CoreDAL.DataAccess.Configuration;
using CoreDAL.DataAccess.Attributes;
using CoreDAL.DataAccess.Base;

namespace CoreDAL.DataAccess.Helpers
{
    /// <summary>
    /// 프로시저 이름 해석 헬퍼
    /// </summary>
    public static class ProcedureNameResolver
    {
        /// <summary>
        /// 파라미터 타입에서 프로시저 이름 추출
        /// </summary>
        public static string ResolveProcedureName(Type parameterType, ProcedureNamingConvention namingConvention)
        {
            if (parameterType == null)
                throw new ArgumentNullException(nameof(parameterType));
            if (namingConvention == null)
                throw new ArgumentNullException(nameof(namingConvention));

            if (!typeof(ProcedureParameter).IsAssignableFrom(parameterType))
            {
                throw new ArgumentException(
                    $"Type '{parameterType.Name}' must inherit from ProcedureParameter",
                    nameof(parameterType));
            }

            // [Procedure] Attribute 확인
            var procedureAttr = parameterType.GetCustomAttribute<ProcedureAttribute>();
            if (procedureAttr?.Name != null)
            {
                return procedureAttr.Name;
            }

            // 네이밍 규칙으로 자동 생성
            return namingConvention.ConvertToProcedureName(parameterType.Name);
        }

        /// <summary>
        /// 파라미터 타입에서 전체 프로시저 이름 추출 (스키마 포함)
        /// </summary>
        public static string ResolveFullProcedureName(Type parameterType, ProcedureNamingConvention namingConvention)
        {
            if (parameterType == null)
                throw new ArgumentNullException(nameof(parameterType));
            if (namingConvention == null)
                throw new ArgumentNullException(nameof(namingConvention));

            if (!typeof(ProcedureParameter).IsAssignableFrom(parameterType))
            {
                throw new ArgumentException(
                    $"Type '{parameterType.Name}' must inherit from ProcedureParameter",
                    nameof(parameterType));
            }

            string procedureName;
            string? schema = null;

            // [Procedure] Attribute 확인
            var procedureAttr = parameterType.GetCustomAttribute<ProcedureAttribute>();
            if (procedureAttr != null)
            {
                procedureName = procedureAttr.Name ?? namingConvention.ConvertToProcedureName(parameterType.Name);
                schema = procedureAttr.Schema ?? namingConvention.DefaultSchema;
            }
            else
            {
                procedureName = namingConvention.ConvertToProcedureName(parameterType.Name);
                schema = namingConvention.DefaultSchema;
            }

            return string.IsNullOrWhiteSpace(schema)
                ? procedureName
                : $"{schema}.{procedureName}";
        }

        /// <summary>
        /// 스키마 추출
        /// </summary>
        public static string? ResolveSchema(Type parameterType, ProcedureNamingConvention namingConvention)
        {
            if (parameterType == null)
                throw new ArgumentNullException(nameof(parameterType));

            var procedureAttr = parameterType.GetCustomAttribute<ProcedureAttribute>();
            return procedureAttr?.Schema ?? namingConvention?.DefaultSchema;
        }

        /// <summary>
        /// 명령 타임아웃 추출
        /// </summary>
        public static int? ResolveCommandTimeout(Type parameterType, int? defaultTimeout = null)
        {
            if (parameterType == null)
                throw new ArgumentNullException(nameof(parameterType));

            var procedureAttr = parameterType.GetCustomAttribute<ProcedureAttribute>();
            return procedureAttr?.CommandTimeout ?? defaultTimeout;
        }

        /// <summary>
        /// 프로시저 설명 추출
        /// </summary>
        public static string? ResolveDescription(Type parameterType)
        {
            if (parameterType == null)
                throw new ArgumentNullException(nameof(parameterType));

            var procedureAttr = parameterType.GetCustomAttribute<ProcedureAttribute>();
            return procedureAttr?.Description;
        }

        /// <summary>
        /// Procedure Attribute 존재 여부 확인
        /// </summary>
        public static bool HasProcedureAttribute(Type parameterType)
        {
            if (parameterType == null)
                throw new ArgumentNullException(nameof(parameterType));

            return parameterType.GetCustomAttribute<ProcedureAttribute>() != null;
        }
    }
}
